using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Invoices;

public record InvoicePdfResult(
    byte[] Content,
    string FileName
);