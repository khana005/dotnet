using System.Security.Claims;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.Web.Controllers;

public class ProductReviewsController : Controller
{
    private readonly IProductReviewService _productReviewService;

    public ProductReviewsController(IProductReviewService productReviewService)
    {
        _productReviewService = productReviewService;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index(int productId, int? complaintId, CancellationToken ct)
    {
        try
        {
            var reviews = await _productReviewService.GetProductReviewsAsync(productId, ct);
            var model = new ProductReviewsViewModel
            {
                ProductId = productId,
                ComplaintId = complaintId,
                Reviews = reviews
            };

            if (User.IsInRole(UserRoles.Consumer))
                model.ConsumerReview = await _productReviewService.GetConsumerProductReviewAsync(productId, CurrentUserId, ct);

            return View(model);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.Consumer)]
    public async Task<IActionResult> Submit(int productId, SubmitProductReviewDto model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Provide a title, a review of at least 10 characters, and a rating from 1 to 5.";
            return RedirectToAction(nameof(Index), new { productId, complaintId = model.ComplaintId });
        }

        try
        {
            await _productReviewService.SubmitProductReviewAsync(productId, CurrentUserId, model, ct);
            TempData["Success"] = "Your product review was submitted.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index), new { productId, complaintId = model.ComplaintId });
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
}
