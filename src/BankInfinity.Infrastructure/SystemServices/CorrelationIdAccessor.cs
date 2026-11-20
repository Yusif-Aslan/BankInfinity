// src/BankInfinity.Infrastructure/SystemServices/CorrelationIdAccessor.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.System;
using Microsoft.AspNetCore.Http;

// Named SystemServices, not System — a sibling namespace literally named "System" would shadow
// the BCL namespace for every file under BankInfinity.Infrastructure.*.
namespace BankInfinity.Infrastructure.SystemServices;

public sealed class CorrelationIdAccessor(IHttpContextAccessor httpContextAccessor) : ICorrelationIdAccessor
{
    public string CorrelationId
    {
        get
        {
            var context = httpContextAccessor.HttpContext;

            if (context is null)
                return string.Empty;

            if (context.Items.TryGetValue(CorrelationIdDefaults.HttpContextItemKey, out var value) && value is string correlationId)
                return correlationId;

            return context.TraceIdentifier;
        }
    }
}
