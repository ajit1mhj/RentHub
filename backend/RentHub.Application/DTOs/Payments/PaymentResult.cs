using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Payments;

public record PaymentResult(
    PaymentOperationStatus Status,
    PaymentDto? Payment = null,
    string? Message = null
);