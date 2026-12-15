using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;
using Xunit;

namespace Bookings.Architecture.Tests;

public sealed class HexagonalDependenciesTests
{
    private static readonly string[] Projects =
    [
        "Bookings.Domain", "Bookings.Application", "Bookings.Contracts",
        "Bookings.Infrastructure", "Bookings.Api", "Bookings.Notifications.Worker"
    ];

    [Theory]
    [InlineData("Bookings.Domain")]
    [InlineData("Bookings.Contracts")]
    [InlineData("Bookings.Application")]
    [InlineData("Bookings.Infrastructure")]
    [InlineData("Bookings.Api")]
    [InlineData("Bookings.Notifications.Worker")]
    public void Dependencies_follow_the_hexagonal_boundaries(string project)
    {
        string[] allowed = project switch
        {
            "Bookings.Application" => ["Bookings.Domain"],
            "Bookings.Infrastructure" => ["Bookings.Application", "Bookings.Domain", "Bookings.Contracts"],
            "Bookings.Api" => ["Bookings.Application", "Bookings.Domain", "Bookings.Infrastructure"],
            "Bookings.Notifications.Worker" => ["Bookings.Contracts"],
            _ => []
        };

        string[] forbiddenTechnology = project switch
        {
            "Bookings.Domain" or "Bookings.Contracts" => ["MediatR", "FluentValidation", "Microsoft.Extensions",
                "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Npgsql", "RabbitMQ", "OpenTelemetry", "Bookings.Messaging"],
            "Bookings.Application" => ["Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Npgsql", "RabbitMQ",
                "OpenTelemetry", "Bookings.Messaging"],
            "Bookings.Notifications.Worker" => ["Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "MediatR", "FluentValidation"],
            _ => []
        };

        var assembly = Assembly.Load(project);
        var forbiddenProjects = Projects.Where(name => name != project && !allowed.Contains(name));
        var rule = Types.InAssembly(assembly).ShouldNot()
            .HaveDependencyOnAny(forbiddenProjects.Concat(forbiddenTechnology).ToArray()).GetResult();
        Assert.True(rule.IsSuccessful, $"{project} uses forbidden dependencies: {string.Join(", ", rule.FailingTypeNames ?? [])}");
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference =>
            Projects.Contains(reference.Name) && !allowed.Contains(reference.Name));
        Assert.DoesNotContain(ReadProjectReferences(project), reference => !allowed.Contains(reference));
    }

    private static IEnumerable<string> ReadProjectReferences(string project)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Bookings.sln")))
            directory = directory.Parent;
        Assert.NotNull(directory);

        var csproj = XDocument.Load(Path.Combine(directory.FullName, "src", project, project + ".csproj"));
        return csproj.Descendants(csproj.Root!.Name.Namespace + "ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/')));
    }
}
