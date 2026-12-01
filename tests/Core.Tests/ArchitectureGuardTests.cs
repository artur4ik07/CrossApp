using Core.Domain;

namespace Core.Tests;

public sealed class ArchitectureGuardTests
{
    [Fact]
    public void CoreAssemblyMustNotReferenceInfrastructureOrWebPackages()
    {
        var coreAssembly = typeof(Order).Assembly;
        var referencedNames = coreAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToList();

        Assert.DoesNotContain(referencedNames, name =>
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Microsoft.Data.Sqlite", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "Infrastructure", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "Api", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "Web", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CoreTypesMustNotExposeInfrastructureNamespaces()
    {
        var coreAssembly = typeof(Order).Assembly;
        var forbiddenPrefixes = new[]
        {
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore",
            "Infrastructure"
        };

        var offendingTypes = coreAssembly
            .GetTypes()
            .Where(t => t.Namespace is not null &&
                        forbiddenPrefixes.Any(p => t.Namespace.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(offendingTypes);
    }
}
