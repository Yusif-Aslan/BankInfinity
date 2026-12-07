// tests/BankInfinity.ArchitectureTests/NamingConventionTests.cs
using BankInfinity.Application.Common.Abstractions;
using FluentAssertions;
using FluentValidation;
using MediatR;
using NetArchTest.Rules;

namespace BankInfinity.ArchitectureTests;

public class NamingConventionTests
{
    [Theory]
    [InlineData(typeof(IRequestHandler<>))]
    [InlineData(typeof(IRequestHandler<,>))]
    [InlineData(typeof(INotificationHandler<>))]
    public void Handlers_AreSealedAndEndWithHandler(Type handlerInterface)
    {
        var handlers = Types.InAssemblies(Assemblies.Production)
            .That()
            .ImplementInterface(handlerInterface)
            .And()
            .AreNotInterfaces();

        var result = handlers
            .Should()
            .BeSealed()
            .And()
            .HaveNameEndingWith("Handler")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Assemblies.Describe(result));
    }

    [Fact]
    public void Handlers_AreDiscovered()
    {
        Types.InAssemblies(Assemblies.Production)
            .That()
            .ImplementInterface(typeof(IRequestHandler<,>))
            .And()
            .AreNotInterfaces()
            .GetTypes()
            .Should()
            .NotBeEmpty();
    }

    [Theory]
    [InlineData(typeof(ICommand))]
    [InlineData(typeof(ICommand<>))]
    public void Commands_EndWithCommand(Type commandInterface)
    {
        var commands = Types.InAssembly(Assemblies.Application)
            .That()
            .ImplementInterface(commandInterface)
            .And()
            .AreNotInterfaces();

        commands.GetTypes().Should().NotBeEmpty();

        var result = commands.Should().HaveNameEndingWith("Command").GetResult();

        result.IsSuccessful.Should().BeTrue(Assemblies.Describe(result));
    }

    [Fact]
    public void Queries_EndWithQuery()
    {
        var queries = Types.InAssembly(Assemblies.Application)
            .That()
            .ImplementInterface(typeof(IQuery<>))
            .And()
            .AreNotInterfaces();

        queries.GetTypes().Should().NotBeEmpty();

        var result = queries.Should().HaveNameEndingWith("Query").GetResult();

        result.IsSuccessful.Should().BeTrue(Assemblies.Describe(result));
    }

    [Fact]
    public void Validators_EndWithValidator()
    {
        var validators = Types.InAssemblies(Assemblies.Production)
            .That()
            .Inherit(typeof(AbstractValidator<>));

        validators.GetTypes().Should().NotBeEmpty();

        var result = validators.Should().HaveNameEndingWith("Validator").GetResult();

        result.IsSuccessful.Should().BeTrue(Assemblies.Describe(result));
    }
}
