using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Reservations;

namespace RentHub.Application.Interfaces;

public interface IReservationService
{
    Task<PagedResult<ReservationListItemDto>> GetAllAsync(
        ReservationQueryDto query,
        CancellationToken cancellationToken = default);

    Task<ReservationDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ReservationResult> CreateAsync(
        CreateReservationDto request,
        CancellationToken cancellationToken = default);

    Task<ReservationResult> CancelAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ReservationStatsDto> GetStatsAsync(
        CancellationToken cancellationToken = default);
    Task<ReservationResult> CheckoutAsync(
    Guid id,
    CheckoutReservationDto request,
    CancellationToken cancellationToken = default);

    Task<ReservationResult> ReturnAsync(
    Guid id,
    ReturnReservationDto request,
    CancellationToken cancellationToken = default);
}