using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Categories;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = AppRoles.Owner + "," +
                   AppRoles.Manager + "," +
                   AppRoles.Staff + "," +
                   AppRoles.Accountant)]
public class CategoriesController : ControllerBase
{
    private readonly ICategoryService _categoryService;

    public CategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {
        var categories = await _categoryService
            .GetAllAsync(cancellationToken);

        return Ok(categories);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var category = await _categoryService
            .GetByIdAsync(id, cancellationToken);

        if (category == null)
            return NotFound();

        return Ok(category);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> Create(
        SaveCategoryDto request,
        CancellationToken cancellationToken)
    {
        var result = await _categoryService
            .CreateAsync(request, cancellationToken);

        return result.Status switch
        {
            CategoryStatus.Success => CreatedAtAction(
                nameof(GetById),
                new { id = result.Category!.Id },
                result.Category),

            CategoryStatus.DuplicateName => Conflict(new
            {
                Message = "Category name already exists."
            }),

            _ => StatusCode(500)
        };
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> Update(
        Guid id,
        SaveCategoryDto request,
        CancellationToken cancellationToken)
    {
        var result = await _categoryService
            .UpdateAsync(id, request, cancellationToken);

        return result.Status switch
        {
            CategoryStatus.Success => Ok(result.Category),

            CategoryStatus.NotFound => NotFound(),

            CategoryStatus.DuplicateName => Conflict(new
            {
                Message = "Category name already exists."
            }),

            _ => StatusCode(500)
        };
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Owner)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _categoryService
            .DeleteAsync(id, cancellationToken);

        return result switch
        {
            CategoryStatus.Success => NoContent(),

            CategoryStatus.NotFound => NotFound(),

            CategoryStatus.InUse => Conflict(new
            {
                Message = "Category cannot be deleted because it is in use."
            }),

            _ => StatusCode(500)
        };
    }
}