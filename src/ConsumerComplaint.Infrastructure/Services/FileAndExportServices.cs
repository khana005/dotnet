using System.Text;
using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Exceptions;
using Microsoft.Extensions.Configuration;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ConsumerComplaint.Infrastructure.Services;

public class LocalSecureFileStorageService : IFileStorageService
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".png", ".jpg", ".jpeg", ".webp", ".mp4"
    };

    private static readonly Dictionary<string, string> ExtensionToMime = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp",
        [".mp4"] = "video/mp4"
    };

    private readonly string _storageRoot;

    public LocalSecureFileStorageService(IConfiguration configuration)
    {
        var configured = configuration["FileStorage:UploadRootPath"];
        _storageRoot = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(AppContext.BaseDirectory, "App_Data", "ComplaintUploads")
            : Path.GetFullPath(configured);

        Directory.CreateDirectory(_storageRoot);
    }

    public async Task<StoredFileResult> SaveFileAsync(FileUploadRequest file, CancellationToken ct = default)
    {
        if (file.Length <= 0)
            throw new DomainException("Uploaded file cannot be empty.");

        if (file.Length > MaxFileSizeBytes)
            throw new DomainException($"File '{file.FileName}' exceeds the maximum allowed size of 10 MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            throw new DomainException($"File type '{ext}' is not supported. Allowed types: PDF, PNG, JPG, WEBP, MP4.");

        var safeOriginalName = Path.GetFileName(file.FileName);
        var storedName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(_storageRoot, storedName);

        using var ms = new MemoryStream();
        await file.Content.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();

        if (!HasValidSignature(ext, bytes))
            throw new DomainException($"File '{safeOriginalName}' failed content signature verification.");

        await File.WriteAllBytesAsync(fullPath, bytes, ct);

        return new StoredFileResult
        {
            OriginalFileName = safeOriginalName,
            StoredFileName = storedName,
            ContentType = ExtensionToMime.TryGetValue(ext, out var mime) ? mime : "application/octet-stream",
            FileSizeBytes = bytes.LongLength
        };
    }

    public Task<Stream> OpenReadAsync(string storedFileName, CancellationToken ct = default)
    {
        var safeFile = Path.GetFileName(storedFileName);
        var fullPath = Path.Combine(_storageRoot, safeFile);
        if (!File.Exists(fullPath))
            throw new NotFoundException("AttachmentFile", safeFile);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult(stream);
    }

    public Task DeleteIfExistsAsync(string storedFileName, CancellationToken ct = default)
    {
        var safeFile = Path.GetFileName(storedFileName);
        var fullPath = Path.Combine(_storageRoot, safeFile);
        if (File.Exists(fullPath))
            File.Delete(fullPath);
        return Task.CompletedTask;
    }

    private static bool HasValidSignature(string ext, byte[] bytes)
    {
        if (bytes.Length < 4) return false;

        return ext.ToLowerInvariant() switch
        {
            ".pdf" => bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46, // %PDF
            ".png" => bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            ".jpg" or ".jpeg" => bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".webp" => bytes.Length >= 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46,
            ".mp4" => bytes.Length >= 8 && bytes[4] == 0x66 && bytes[5] == 0x74 && bytes[6] == 0x79 && bytes[7] == 0x70, // ftyp
            _ => false
        };
    }
}

public class QrCodeService : IQrCodeService
{
    public string GenerateSvgQrCode(string payloadText)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payloadText, QRCodeGenerator.ECCLevel.Q);
        var svgQr = new SvgQRCode(data);
        return svgQr.GetGraphic(5);
    }

    public byte[] GeneratePngQrCode(string payloadText)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payloadText, QRCodeGenerator.ECCLevel.Q);
        var pngQr = new PngByteQRCode(data);
        return pngQr.GetGraphic(8);
    }
}

public class PdfReportService : IPdfReportService
{
    private readonly IQrCodeService _qrCodeService;

    public PdfReportService(IQrCodeService qrCodeService)
    {
        _qrCodeService = qrCodeService;
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GenerateComplaintAcknowledgementPdf(ComplaintDetailDto complaint, string trackingUrl)
    {
        var qrBytes = _qrCodeService.GeneratePngQrCode(trackingUrl);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor("#1e293b"));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("CONSUMER COMPLAINT & PRODUCT FEEDBACK PORTAL").Bold().FontSize(15).FontColor("#0f294a");
                        col.Item().Text("Official Complaint Acknowledgement Receipt").FontSize(11).FontColor("#0d9488");
                        col.Item().PaddingTop(4).Text($"Reference ID: {complaint.ReferenceNumber}").Bold().FontSize(12);
                    });
                    row.ConstantItem(84).Image(qrBytes);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Border(1).BorderColor("#cbd5e1").Background("#f8fafc").Padding(12).Column(box =>
                    {
                        box.Spacing(4);
                        box.Item().Text($"Title: {complaint.Title}").Bold().FontSize(11);
                        box.Item().Text($"Company: {complaint.CompanyName}   |   Product: {complaint.ProductName} ({complaint.ProductSku})");
                        box.Item().Text($"Category: {complaint.CategoryName}   |   Priority: {complaint.Priority}");
                        box.Item().Text($"Current Status: {complaint.Status}   |   Escalation Level: {complaint.EscalationLevel}");
                        box.Item().Text($"Submitted (UTC): {complaint.CreatedAtUtc:yyyy-MM-dd HH:mm}   |   SLA Deadline (UTC): {complaint.SlaDeadlineUtc:yyyy-MM-dd HH:mm}");
                    });

                    col.Item().Text("Consumer & Purchase Summary").Bold().FontSize(11).FontColor("#0f294a");
                    col.Item().Text($"Consumer: {complaint.ConsumerName} ({complaint.ConsumerEmail})");
                    col.Item().Text($"Purchase Date: {complaint.PurchaseDate:yyyy-MM-dd}   |   Invoice #: {complaint.InvoiceNumber ?? "N/A"}   |   Amount: {(complaint.PurchaseAmount.HasValue ? $"${complaint.PurchaseAmount:F2}" : "N/A")}");

                    if (complaint.IsMedTechCategory || !string.IsNullOrWhiteSpace(complaint.DeviceModel))
                    {
                        col.Item().Text("MedTech Device Details").Bold().FontSize(11).FontColor("#0f294a");
                        col.Item().Text($"Model: {complaint.DeviceModel ?? "N/A"} | Batch/Lot: {complaint.BatchLotNumber ?? "N/A"} | Manufacturer: {complaint.ManufacturerName ?? "N/A"} | Severity: {complaint.IncidentSeverity}");
                    }

                    col.Item().Text("Complaint Description").Bold().FontSize(11).FontColor("#0f294a");
                    col.Item().Border(1).BorderColor("#e2e8f0").Padding(10).Text(complaint.Description);

                    col.Item().Text("Track online at: " + trackingUrl).FontSize(9).FontColor("#475569");
                    col.Item().PaddingTop(8).Text("Disclaimer: This receipt confirms submission within this demonstration consumer protection portal and does not replace mandatory statutory or regulatory reporting.").FontSize(8).FontColor("#64748b");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Generated UTC: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
                    x.Span("  |  Page ");
                    x.CurrentPageNumber();
                });
            });
        }).GeneratePdf();
    }
}

public class ExportService : IExportService
{
    public byte[] ExportComplaintsToCsv(IEnumerable<ComplaintSummaryDto> complaints)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ReferenceNumber,Title,ConsumerName,CompanyName,ProductName,CategoryName,Priority,Status,EscalationLevel,CreatedAtUtc,SlaDeadlineUtc,IsOverdue");

        foreach (var c in complaints)
        {
            sb.AppendLine(string.Join(",",
                CsvCell(c.ReferenceNumber),
                CsvCell(c.Title),
                CsvCell(c.ConsumerName),
                CsvCell(c.CompanyName),
                CsvCell(c.ProductName),
                CsvCell(c.CategoryName),
                CsvCell(c.Priority.ToString()),
                CsvCell(c.Status.ToString()),
                CsvCell(c.EscalationLevel.ToString()),
                CsvCell(c.CreatedAtUtc.ToString("O")),
                CsvCell(c.SlaDeadlineUtc.ToString("O")),
                CsvCell(c.IsOverdue.ToString())));
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string CsvCell(string? value)
    {
        var s = value ?? string.Empty;
        // Mitigate CSV formula injection
        if (s.StartsWith('=') || s.StartsWith('+') || s.StartsWith('-') || s.StartsWith('@'))
            s = "'" + s;
        s = s.Replace("\"", "\"\"");
        return $"\"{s}\"";
    }
}
