using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Reports;

public class FinancialReportQueryDto
{
    [Range(2000, 2100)]
    public int? Year { get; set; }
}