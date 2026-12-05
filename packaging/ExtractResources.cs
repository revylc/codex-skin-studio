using System.IO;
using System.Linq;
using System.Reflection;

internal static class ExtractResources
{
    static void Main(string[] args)
    {
        Assembly original = Assembly.LoadFile(args[0]);
        foreach (string name in args.Skip(1))
        {
            using (Stream source = original.GetManifestResourceStream(name))
            {
                if (source == null) throw new InvalidDataException("Missing launcher resource " + name);
                using (Stream output = File.Open(name, FileMode.CreateNew)) source.CopyTo(output);
            }
        }
    }
}
