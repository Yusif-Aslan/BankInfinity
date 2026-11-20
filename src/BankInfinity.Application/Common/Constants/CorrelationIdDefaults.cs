// src/BankInfinity.Application/Common/Constants/CorrelationIdDefaults.cs
namespace BankInfinity.Application.Common.Constants;

/// <summary>
/// Shared between the Api's <c>CorrelationIdMiddleware</c> (which sets these) and
/// Infrastructure's <c>ICorrelationIdAccessor</c> implementation (which reads them), so a
/// transfer and its downstream consumers can share one traceable id.
/// </summary>
public static class CorrelationIdDefaults
{
    public const string HeaderName = "X-Correlation-ID";

    public const string HttpContextItemKey = "CorrelationId";
}
