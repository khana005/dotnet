using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.API.Controllers;

[Route("api/v1/products/{productId:int}/reviews")]
public class ProductReviewsApiController : ApiBaseController
{
    private readonly IProductReviewService _productReviewService;

    public ProductReviewsApiController(IProductReviewService productReviewService)
    {
        _productReviewService = productReviewService;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ProductReviewDto>>>> Get(int productId, CancellationToken ct)
    {
        var reviews = await _productReviewService.GetProductReviewsAsync(productId, ct);
        return OkEnvelope(reviews);
    }

    [HttpPost]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = UserRoles.Consumer)]
    [ProducesResponseType(typeof(ApiResponse<ProductReviewDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse<ProductReviewDto>>> Submit(
        int productId,
        [FromBody] SubmitProductReviewDto dto,
        CancellationToken ct)
    {
        var review = await _productReviewService.SubmitProductReviewAsync(productId, CurrentUserId, dto, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<ProductReviewDto>.Ok(review, "Product review submitted.", CorrelationId));
    }
}
