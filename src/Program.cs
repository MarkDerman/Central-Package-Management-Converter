using System.Xml.Linq;

namespace CPMConverter;

public class Program
{
    public static void Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("Usage: dotnet run <solution-folder>");
            return;
        }

        var root = Path.GetFullPath(args[0]);

        if (!Directory.Exists(root))
        {
            Console.WriteLine($"Folder does not exist: {root}");
            return;
        }

        var csprojFiles = Directory.GetFiles(root, "*.csproj", SearchOption.AllDirectories);

        var packageVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        Console.WriteLine($"Found {csprojFiles.Length} project(s).");

// Step 1: Extract PackageReferences
        foreach (var file in csprojFiles)
        {
            var doc = XDocument.Load(file);

            var packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference");

            foreach (var pr in packageRefs)
            {
                var include = pr.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(include))
                    continue;

                string? version = pr.Attribute("Version")?.Value;

                // Handle <Version> child element
                if (version == null)
                {
                    version = pr.Elements()
                        .FirstOrDefault(e => e.Name.LocalName == "Version")
                        ?.Value;
                }

                if (string.IsNullOrWhiteSpace(version))
                    continue;

                if (!packageVersions.TryGetValue(include, out var existing))
                {
                    packageVersions[include] = version;
                }
                else if (existing != version)
                {
                    Console.WriteLine($"⚠ Version conflict for {include}: '{existing}' vs '{version}' — keeping '{existing}'");
                }
            }
        }

// Step 2: Write Directory.Packages.props
        var propsPath = Path.Combine(root, "Directory.Packages.props");

        var propsDoc = new XDocument(
            new XElement("Project",
                new XElement("ItemGroup",
                    packageVersions
                        .OrderBy(kvp => kvp.Key)
                        .Select(kvp =>
                            new XElement("PackageVersion",
                                new XAttribute("Include", kvp.Key),
                                new XAttribute("Version", kvp.Value)
                            )
                        )
                )
            )
        );

        propsDoc.Save(propsPath);

        Console.WriteLine($"Created {propsPath} with {packageVersions.Count} packages.");

// Step 3: Remove versions from csproj files
        foreach (var file in csprojFiles)
        {
            var doc = XDocument.Load(file);
            var changed = false;

            var packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference");

            foreach (var pr in packageRefs)
            {
                // Remove Version attribute
                var versionAttr = pr.Attribute("Version");
                if (versionAttr != null)
                {
                    versionAttr.Remove();
                    changed = true;
                }

                // Remove <Version> element
                var versionElement = pr.Elements()
                    .FirstOrDefault(e => e.Name.LocalName == "Version");

                if (versionElement != null)
                {
                    versionElement.Remove();
                    changed = true;
                }
            }

            if (changed)
            {
                doc.Save(file);
                Console.WriteLine($"Updated {file}");
            }
        }

        Console.WriteLine("✅ Central package management conversion complete.");
    }
}