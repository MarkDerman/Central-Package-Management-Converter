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

        string root = Path.GetFullPath(args[0]);

        if (!Directory.Exists(root))
        {
            Console.WriteLine($"Folder does not exist: {root}");
            return;
        }

        string[] csprojFiles = Directory.GetFiles(root, "*.csproj", SearchOption.AllDirectories);

        Dictionary<string, string> packageVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        Console.WriteLine($"Found {csprojFiles.Length} project(s).");

// Step 1: Extract PackageReferences
        foreach (string file in csprojFiles)
        {
            XDocument doc = XDocument.Load(file);

            IEnumerable<XElement> packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference");

            foreach (XElement pr in packageRefs)
            {
                string? include = pr.Attribute("Include")?.Value;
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

                if (!packageVersions.TryGetValue(include, out string? existing))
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
        string propsPath = Path.Combine(root, "Directory.Packages.props");

        XElement project = new XElement("Project");
        project.Add(new XElement("PropertyGroup",
            new XElement("ManagePackageVersionsCentrally",true)));
        
        project.Add(new XElement("ItemGroup",
                    packageVersions.OrderBy(kvp => kvp.Key)
                        .Select(kvp => new XElement("PackageVersion",
                                new XAttribute("Include", kvp.Key),
                                new XAttribute("Version", kvp.Value)))));
        
        XDocument propsDoc = new XDocument(project);
        propsDoc.Save(propsPath);

        Console.WriteLine($"Created {propsPath} with {packageVersions.Count} packages.");

// Step 3: Remove versions from csproj files
        foreach (string file in csprojFiles)
        {
            XDocument doc = XDocument.Load(file);
            bool changed = false;

            IEnumerable<XElement> packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference");

            foreach (XElement pr in packageRefs)
            {
                // Remove Version attribute
                XAttribute? versionAttr = pr.Attribute("Version");
                if (versionAttr != null)
                {
                    versionAttr.Remove();
                    changed = true;
                }

                // Remove <Version> element
                XElement? versionElement = pr.Elements()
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