// tests/BankInfinity.ArchitectureTests/DomainEncapsulationTests.cs
using System.Reflection;
using BankInfinity.Domain.Common;
using FluentAssertions;
using NetArchTest.Rules;

namespace BankInfinity.ArchitectureTests;

public class DomainEncapsulationTests
{
    [Fact]
    public void Entities_ExposeNoPublicSetters()
    {
        var entities = Types.InAssembly(Assemblies.Domain)
            .That()
            .Inherit(typeof(Entity))
            .GetTypes()
            .Append(typeof(Entity))
            .ToList();

        entities.Should().Contain(typeof(Domain.Entities.Account));

        // PropertyInfo.SetMethod includes non-public accessors, so IsPublic tells a public
        // `set`/`init` apart from the `private set` that EF Core materialization relies on.
        var violations = entities
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            .Where(property => property.SetMethod is { IsPublic: true })
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")
            .Distinct()
            .ToList();

        violations.Should().BeEmpty();
    }
}
