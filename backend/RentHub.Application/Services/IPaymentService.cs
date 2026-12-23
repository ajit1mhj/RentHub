using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.DTOs.Payments;

namespace RentHub.Application.Interfaces;

public interface IPaymentService
{
    Task<PaymentResult> CreateAsync(
        CreatePaymentDto request,
        CancellationToken cancellationToken = default);

    Task<PaymentDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}