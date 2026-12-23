using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.DTOs.Deposits;
using RentHub.Application.DTOs.Payments;

namespace RentHub.Application.Interfaces;

public interface IDepositService
{
    Task<PaymentResult> CollectAsync(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> RefundAsync(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> ApplyAsync(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken = default);

    Task<DepositSummaryDto?> GetSummaryAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default);
}