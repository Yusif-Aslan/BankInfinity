// tests/BankInfinity.ArchitectureTests/Assemblies.cs
using System.Reflection;
using BankInfinity.Domain.Common;
using TestResult = NetArchTest.Rules.TestResult;

namespace BankInfinity.ArchitectureTests;

internal static class Assemblies
{
    public static readonly Assembly Domain = typeof(Entity).Assembly;

    public static readonly Assembly Application = typeof(global::BankInfinity.Application.DependencyInjection).Assembly;

    public static readonly Assembly Infrastructure = typeof(global::BankInfinity.Infrastructure.DependencyInjection).Assembly;

    public static readonly Assembly Api = typeof(Program).Assembly;

    public static readonly Assembly[] Production = [Domain, Application, Infrastructure, Api];

    public static string Describe(TestResult result) =>
        result.IsSuccessful
            ? string.Empty
            : "violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
