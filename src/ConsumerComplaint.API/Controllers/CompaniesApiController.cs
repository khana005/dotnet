using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.API.Controllers;

[Route("api/v1/companies")]
public class CompaniesApiController : ApiBaseController
{
    private readonly ICompanyService _companyService;
    private readonly IComplaintService _complaintService;

    public CompaniesApiController(ICompanyService companyService, IComplaintService complaintService)
    {
        _companyService = companyService;
        _complaintService = complaintService;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CompanyPublicDto>>>> GetCompanies([FromQuery] string? search, CancellationToken ct)
    {
        var list = await _companyService.GetPublicCompaniesAsync(search, verifiedOnly: true, ct);
        return OkEnvelope(list);
    }

    [HttpGet("{id:int}/products")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ProductDto>>>> GetProducts(int id, CancellationToken ct)
    {
        var products = await _companyService.GetProductsByCompanyAsync(id, ct);
        return OkEnvelope(products);
    }

    [HttpGet("{id:int}/complaints")]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = $"{UserRoles.CompanyRepresentative},{UserRoles.Admin}")]
    public async Task<ActionResult<ApiResponse<PagedResult<ComplaintSummaryDto>>>> GetCompanyComplaints(int id, [FromQuery] ComplaintFilterDto filter, CancellationToken ct)
    {
        filter.CompanyId = id;
        var result = await _complaintService.GetComplaintsAsync(filter, CurrentUserId, CurrentUserRoles, ct);
        return OkEnvelope(result);
    }
}
