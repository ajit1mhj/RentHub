using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Domain.Enums;

public enum PaymentKind
{
    RentalPayment = 1,
    DepositReceived = 2,
    DepositRefund = 3,
    DepositAppliedToCharges = 4
}