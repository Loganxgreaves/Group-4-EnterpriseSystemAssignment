namespace SmartMeter.Contracts.Configuration;

public static class PathResolver
{
    public static string ResolveExistingFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (Path.IsPathFullyQualified(path))
        {
            if (File.Exists(path))
            {
                return Path.GetFullPath(path);
            }

            throw new FileNotFoundException("The file was not found.", path);
        }

        foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var candidate = Path.GetFullPath(path, root);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("The file was not found.", path);
    }
}
