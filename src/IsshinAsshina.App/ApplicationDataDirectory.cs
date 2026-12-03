using System.IO;

namespace IsshinAsshina.App;

public static class ApplicationDataDirectory
{
    public static string Resolve(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        string? configuredDirectory = null;
        var hasConfiguredDirectory = false;
        for (var index = 0; index < arguments.Count; index++)
        {
            if (!string.Equals(arguments[index], "--data-directory", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Argument non reconnu : {arguments[index]}", nameof(arguments));
            }

            if (hasConfiguredDirectory || index + 1 >= arguments.Count)
            {
                throw new ArgumentException(
                    "L'option --data-directory doit être fournie une seule fois avec un chemin.",
                    nameof(arguments));
            }

            hasConfiguredDirectory = true;
            configuredDirectory = arguments[++index];
        }

        if (configuredDirectory is null)
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IsshinAsshina");
        }

        if (string.IsNullOrWhiteSpace(configuredDirectory)
            || !Path.IsPathFullyQualified(configuredDirectory))
        {
            throw new ArgumentException(
                "Le chemin de --data-directory doit être absolu.",
                nameof(arguments));
        }

        var fullPath = Path.GetFullPath(configuredDirectory);
        if (File.Exists(fullPath))
        {
            throw new ArgumentException(
                "Le chemin de --data-directory désigne un fichier, pas un dossier.",
                nameof(arguments));
        }

        return fullPath;
    }
}
