using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Usage;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Usage;

// What the SPA reports about how a project's screens are used, where no write already tells the server.
[Route("api/projects/{id:guid}/usage")]
public sealed class ProjectUsageController(BacklogSorts sorts, TimelineUsage timeline, BoardFilterUsage boardFilter, InspectionMetricsUsage inspectionMetrics, RetroThemeSheetUsage themeSheet, PromptsUsage prompts, DescriptionTicketUsage descriptionTickets, BoardLinkUsage boardLinks) : ApiControllerBase
{
    [HttpPost("backlog-sort")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> BacklogSort(Guid id, BacklogSortDto request, CancellationToken cancellationToken)
    {
        await sorts.ReportAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("timeline-opened")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> TimelineOpened(Guid id, TimelineOpenedDto request, CancellationToken cancellationToken)
    {
        await timeline.OpenedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("timeline-bar-selected")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> TimelineBarSelected(Guid id, CancellationToken cancellationToken)
    {
        await timeline.BarSelectedAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("board-filter-opened")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> BoardFilterOpened(Guid id, BoardFilterOpenedDto request, CancellationToken cancellationToken)
    {
        await boardFilter.OpenedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("board-health-filtered")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> BoardHealthFiltered(Guid id, BoardHealthFilteredDto request, CancellationToken cancellationToken)
    {
        await boardFilter.HealthFilteredAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("board-tag-filtered")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> BoardTagFiltered(Guid id, BoardTagFilteredDto request, CancellationToken cancellationToken)
    {
        await boardFilter.TagFilteredAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("board-tags-displayed")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> BoardTagsDisplayed(Guid id, BoardTagsDisplayedDto request, CancellationToken cancellationToken)
    {
        await boardFilter.TagsDisplayedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("inspection-metrics-viewed")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> InspectionMetricsViewed(Guid id, InspectionMetricsViewedDto request, CancellationToken cancellationToken)
    {
        await inspectionMetrics.ViewedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("inspection-metrics-period-opened")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> InspectionMetricsPeriodOpened(Guid id, InspectionMetricsPeriodOpenedDto request, CancellationToken cancellationToken)
    {
        await inspectionMetrics.PeriodOpenedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("inspection-metrics-task-opened")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> InspectionMetricsTaskOpened(Guid id, InspectionMetricsTaskOpenedDto request, CancellationToken cancellationToken)
    {
        await inspectionMetrics.TaskOpenedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("retro-theme-sheet-opened")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> RetroThemeSheetOpened(Guid id, RetroThemeSheetOpenedDto request, CancellationToken cancellationToken)
    {
        await themeSheet.OpenedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("prompts-opened")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> PromptsOpened(Guid id, CancellationToken cancellationToken)
    {
        await prompts.OpenedAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("prompt-customize-opened")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> PromptCustomizeOpened(Guid id, PromptCustomizeOpenedDto request, CancellationToken cancellationToken)
    {
        await prompts.CustomizeOpenedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("prompts-search-picked")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> PromptsSearchPicked(Guid id, PromptsSearchPickedDto request, CancellationToken cancellationToken)
    {
        await prompts.SearchPickedAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("description-ticket-opened")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> DescriptionTicketOpened(Guid id, CancellationToken cancellationToken)
    {
        await descriptionTickets.OpenedAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("board-opened-from-item")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public async Task<NoContentResult> BoardOpenedFromItem(Guid id, BoardOpenedFromItemDto request, CancellationToken cancellationToken)
    {
        await boardLinks.OpenedAsync(id, request, cancellationToken);
        return NoContent();
    }
}
