// src/BankInfinity.Application/Common/Interfaces/System/IDateTimeProvider.cs
namespace BankInfinity.Application.Common.Interfaces.System;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}