using System.Reflection;

namespace Game.Server.Hosting;

/// <summary>
/// What a feature folder brings along. The server finds every class with this at the start and makes it with its empty
/// constructor, so a new feature edits no shared file. Migrations and calls are found by themselves too: server/README.md.
/// </summary>
public interface IFeature
{
    void AddServices(IServiceCollection services);
}

internal static class Features
{
    public static void AddFeatures(this IServiceCollection services, IEnumerable<Assembly> assemblies)
    {
        var features = assemblies.Distinct().SelectMany(a => a.GetTypes())
            .Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(IFeature)))
            .OrderBy(t => t.FullName, StringComparer.Ordinal); // the same order on every machine
        foreach (var feature in features) ((IFeature)Activator.CreateInstance(feature)!).AddServices(services);
    }
}
