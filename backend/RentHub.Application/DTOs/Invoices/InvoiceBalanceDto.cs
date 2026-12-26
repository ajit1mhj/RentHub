namespace RentHub.Application.DTOs.Invoices;

public record InvoiceBalanceDto(
    Guid Id,
    Guid ReservationId,
    string InvoiceNumber,
    string ReservationCode,
    string CustomerName,
    decimal TotalAmount,
    decimal RentalPayments,
    decimal DepositApplied,
    decimal PaidAmount,
    decimal OutstandingBalance,
    InvoicePaymentStatus PaymentStatus,
    DateTimeOffset IssuedAtUtc
);