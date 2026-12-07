// tests/BankInfinity.ArchitectureTests/LayerDependencyTests.cs
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using NetArchTest.Rules;

namespace BankInfinity.ArchitectureTests;

public class LayerDependencyTests
{
    [Fact]
    public void Domain_DoesNotDependOnOtherProjectsOrFrameworks()
    {
        var result = Types.InAssembly(Assemblies.Domain)
            .Should()
            .NotHaveDependencyOnAny(
                "BankInfinity.Application",
                "BankInfinity.Infrastructure",
                "BankInfinity.Api",
                "Microsoft.EntityFrameworkCore",
                "MediatR",
                "FluentValidation",
                "Npgsql",
                "RabbitMQ")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Assemblies.Describe(result));
    }

    [Fact]
    public void Application_DoesNotDependOnInfrastructureApiOrDrivers()
    {
        var result = Types.InAssembly(Assemblies.Application)
            .Should()
            .NotHaveDependencyOnAny(
                "BankInfinity.Infrastructure",
                "BankInfinity.Api",
                "Npgsql",
                "RabbitMQ")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Assemblies.Describe(result));
    }

    [Fact]
    public void Infrastructure_DoesNotDependOnApi()
    {
        var result = Types.InAssembly(Assemblies.Infrastructure)
            .Should()
            .NotHaveDependencyOn("BankInfinity.Api")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Assemblies.Describe(result));
    }

    [Fact]
    public void Controllers_DoNotDependOnInfrastructureOrDbContext()
    {
        var controllers = Types.InAssembly(Assemblies.Api)
            .That()
            .Inherit(typeof(ControllerBase));

        controllers.GetTypes().Should().NotBeEmpty();

        var result = controllers
            .ShouldNot()
            .HaveDependencyOnAny(
                "BankInfinity.Infrastructure",
                "Microsoft.EntityFrameworkCore.DbContext")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Assemblies.Describe(result));
    }
}
