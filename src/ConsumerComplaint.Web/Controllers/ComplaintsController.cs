using System.Security.Claims;
using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.Web.Controllers;

[Authorize]
public class ComplaintsController : Controller
{
    private readonly IComplaintService _complaintService;
    private readonly ICompanyService _companyService;
    private readonly IQrCodeService _qrCodeService;
    private readonly IPdfReportService _pdfService;
    private readonly IExportService _exportService;

    public ComplaintsController(
        IComplaintService complaintService,
        ICompanyService companyService,
        IQrCodeService qrCodeService,
        IPdfReportService pdfService,
        IExportService exportService)
    {
        _complaintService = complaintService;
        _companyService = companyService;
        _qrCodeService = qrCodeService;
        _pdfService = pdfService;
        _exportService = exportService;
    }

    [Authorize(Roles = UserRoles.Consumer)]
    public async Task<IActionResult> Index(ComplaintFilterDto filter, CancellationToken ct)
    {
        filter.PageSize = Math.Clamp(filter.PageSize, 1, 50);
        var result = await _complaintService.GetConsumerComplaintsAsync(CurrentUserId, filter, ct);
        return View(result);
    }

    [Authorize(Roles = UserRoles.Consumer)]
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var model = new ComplaintCreateViewModel();
        await PopulateComplaintOptionsAsync(model, ct);
        return View(model);
    }

    [Authorize(Roles = UserRoles.Consumer)]
    [HttpPost]
    [RequestSizeLimit(55 * 1024 * 1024)]
    public async Task<IActionResult> Create(ComplaintCreateViewModel model, CancellationToken ct)
    {
        if (model.Attachments.Count > 5)
            ModelState.AddModelError(nameof(model.Attachments), "You can attach up to five files.");

        if (!ModelState.IsValid)
        {
            await PopulateComplaintOptionsAsync(model, ct);
            return View(model);
        }

        var uploads = new List<FileUploadRequest>();
        try
        {
            foreach (var file in model.Attachments)
            {
                uploads.Add(new FileUploadRequest
                {
                    FileName = file.FileName,
                    ContentType = file.ContentType,
                    Length = file.Length,
                    Content = file.OpenReadStream()
                });
            }

            var complaint = await _complaintService.CreateComplaintAsync(CurrentUserId, new CreateComplaintDto
            {
                CompanyId = model.CompanyId,
                ProductId = model.ProductId,
                CategoryId = model.CategoryId,
                SubcategoryId = model.SubcategoryId,
                Title = model.Title,
                Description = model.Description,
                Priority = model.Priority,
                PurchaseDate = model.PurchaseDate,
                PurchaseAmount = model.PurchaseAmount,
                InvoiceNumber = model.InvoiceNumber,
                DeviceModel = model.DeviceModel,
                BatchLotNumber = model.BatchLotNumber,
                ManufacturerName = model.ManufacturerName,
                IncidentSeverity = model.IncidentSeverity
            }, uploads, ct);

            TempData["Success"] = $"Complaint {complaint.ReferenceNumber} was submitted.";
            return RedirectToAction(nameof(Details), new { id = complaint.Id });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateComplaintOptionsAsync(model, ct);
            return View(model);
        }
        finally
        {
            foreach (var upload in uploads)
                await upload.Content.DisposeAsync();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        try
        {
            var detail = await _complaintService.GetComplaintByIdAsync(id, CurrentUserId, CurrentUserRoles, ct);
            var trackingUrl = Url.Action(nameof(Track), "Complaints", new { referenceNumber = detail.ReferenceNumber }, Request.Scheme) ?? detail.ReferenceNumber;
            ViewBag.QrSvg = _qrCodeService.GenerateSvgQrCode(trackingUrl);
            return View(detail);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (UnauthorizedDomainException)
        {
            return Forbid();
        }
    }

    [HttpGet]
    public async Task<IActionResult> DownloadPdf(int id, CancellationToken ct)
    {
        try
        {
            var detail = await _complaintService.GetComplaintByIdAsync(id, CurrentUserId, CurrentUserRoles, ct);
            var trackingUrl = Url.Action(nameof(Track), "Complaints", new { referenceNumber = detail.ReferenceNumber }, Request.Scheme) ?? detail.ReferenceNumber;
            var pdfBytes = _pdfService.GenerateComplaintAcknowledgementPdf(detail, trackingUrl);
            return File(pdfBytes, "application/pdf", $"Acknowledgement-{detail.ReferenceNumber}.pdf");
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (UnauthorizedDomainException)
        {
            return Forbid();
        }
    }

    [HttpGet]
    [Authorize(Roles = UserRoles.Consumer)]
    public async Task<IActionResult> ExportCsv(CancellationToken ct)
    {
        var result = await _complaintService.GetConsumerComplaintsAsync(CurrentUserId, new ComplaintFilterDto { PageSize = 100 }, ct);
        var csv = _exportService.ExportComplaintsToCsv(result.Items);
        return File(csv, "text/csv", $"MyComplaints-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Track(string? referenceNumber, CancellationToken ct)
    {
        var model = new ComplaintTrackViewModel();
        if (!string.IsNullOrWhiteSpace(referenceNumber))
        {
            model.ReferenceNumber = referenceNumber.Trim();
            model.Searched = true;
            model.Complaint = await _complaintService.TrackByReferenceAsync(model.ReferenceNumber, ct);
        }
        return View(model);
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Track(ComplaintTrackViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        model.Searched = true;
        model.Complaint = await _complaintService.TrackByReferenceAsync(model.ReferenceNumber, ct);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = $"{UserRoles.Consumer},{UserRoles.CompanyRepresentative},{UserRoles.Admin}")]
    public async Task<IActionResult> AddMessage(int id, AddComplaintMessageDto model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            SetValidationError("Enter a message between 2 and 2,000 characters.");
            return RedirectToAction(nameof(Details), new { id });
        }

        try
        {
            await _complaintService.AddMessageAsync(id, CurrentUserId, CurrentUserRoles, model, ct);
            TempData["Success"] = "Your message was sent.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = $"{UserRoles.Consumer},{UserRoles.CompanyRepresentative},{UserRoles.Admin}")]
    public async Task<IActionResult> Escalate(int id, EscalateComplaintDto model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            SetValidationError("Enter an escalation reason between 10 and 1,000 characters.");
            return RedirectToAction(nameof(Details), new { id });
        }

        return await RunComplaintActionAsync(id, async () =>
        {
            await _complaintService.EscalateComplaintAsync(id, CurrentUserId, CurrentUserRoles, model, ct);
            return "Complaint escalated.";
        });
    }

    [HttpPost]
    [Authorize(Roles = $"{UserRoles.CompanyRepresentative},{UserRoles.Admin}")]
    public async Task<IActionResult> UpdateStatus(int id, UpdateComplaintStatusDto model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            SetValidationError("Choose a valid complaint status.");
            return RedirectToAction(nameof(Details), new { id });
        }

        return await RunComplaintActionAsync(id, async () =>
        {
            await _complaintService.UpdateStatusAsync(id, CurrentUserId, CurrentUserRoles, model, ct);
            return "Complaint status updated.";
        });
    }

    [HttpPost]
    [Authorize(Roles = $"{UserRoles.CompanyRepresentative},{UserRoles.Admin}")]
    public async Task<IActionResult> Resolve(int id, ResolveComplaintDto model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            SetValidationError("Enter a resolution summary of at least 10 characters.");
            return RedirectToAction(nameof(Details), new { id });
        }

        return await RunComplaintActionAsync(id, async () =>
        {
            await _complaintService.ResolveComplaintAsync(id, CurrentUserId, CurrentUserRoles, model, ct);
            return "Resolution recorded.";
        });
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.Consumer)]
    public async Task<IActionResult> Reopen(int id, ReopenComplaintDto model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            SetValidationError("Enter a reason for reopening the complaint.");
            return RedirectToAction(nameof(Details), new { id });
        }

        return await RunComplaintActionAsync(id, async () =>
        {
            await _complaintService.ReopenComplaintAsync(id, CurrentUserId, model, ct);
            return "Complaint reopened.";
        });
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.Consumer)]
    public async Task<IActionResult> Feedback(int id, SubmitFeedbackDto model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            SetValidationError("Choose ratings between 1 and 5.");
            return RedirectToAction(nameof(Details), new { id });
        }

        return await RunComplaintActionAsync(id, async () =>
        {
            await _complaintService.SubmitFeedbackAsync(id, CurrentUserId, model, ct);
            return "Thank you for rating the resolution.";
        });
    }

    [HttpPost]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [Authorize(Roles = $"{UserRoles.Consumer},{UserRoles.CompanyRepresentative},{UserRoles.Admin}")]
    public async Task<IActionResult> AddAttachment(int id, IFormFile file, AttachmentType type, bool isInternalOnly, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Choose a non-empty file to upload.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await using var stream = file.OpenReadStream();
        try
        {
            await _complaintService.AddAttachmentAsync(id, CurrentUserId, CurrentUserRoles, new FileUploadRequest
            {
                FileName = file.FileName,
                ContentType = file.ContentType,
                Length = file.Length,
                Content = stream
            }, type, isInternalOnly, ct);
            TempData["Success"] = "Attachment uploaded.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    [Authorize(Roles = $"{UserRoles.Consumer},{UserRoles.CompanyRepresentative},{UserRoles.Admin}")]
    public async Task<IActionResult> DownloadAttachment(int id, CancellationToken ct)
    {
        try
        {
            var file = await _complaintService.DownloadAttachmentAsync(id, CurrentUserId, CurrentUserRoles, ct);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (UnauthorizedDomainException)
        {
            return Forbid();
        }
    }

    private async Task PopulateComplaintOptionsAsync(ComplaintCreateViewModel model, CancellationToken ct)
    {
        model.Companies = await _companyService.GetPublicCompaniesAsync(verifiedOnly: true, ct: ct);
        model.Categories = (await _companyService.GetCategoriesAsync(ct: ct))
            .Where(category => category.ParentCategoryId is null)
            .ToList();
    }

    private async Task<IActionResult> RunComplaintActionAsync(int id, Func<Task<string>> action)
    {
        try
        {
            TempData["Success"] = await action();
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private void SetValidationError(string message) => TempData["Error"] = message;

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private IReadOnlyList<string> CurrentUserRoles => User.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToList();
}
