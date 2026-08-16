using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Json.Schema;

namespace AppSettings.ConfGenerator.MSBuild.Generator;

public static class CodeGenerator
{
    public static List<string> Generate(string schemaPath, JsonSchema schema, string confDir, string confNamespace)
    {
        Directory.CreateDirectory(confDir);
        var generatedFiles = new List<string>();

        var parser = new SchemaParser(schemaPath);
        var (appConfClass, definitionClasses) = parser.Parse();

        // 1. Generate referenced definition classes
        foreach (var defClass in definitionClasses)
        {
            var filePath = Path.Combine(confDir, $"{defClass.ClassName}.cs");
            var code = CSharpCodeWriter.WriteClass(defClass, confNamespace);
            WriteIfChanged(filePath, code);
            generatedFiles.Add(filePath);
        }

        // 2. Generate AppConf.cs
        var appConfPath = Path.Combine(confDir, "AppConf.cs");
        var appConfCode = CSharpCodeWriter.WriteClass(appConfClass, confNamespace);
        WriteIfChanged(appConfPath, appConfCode);
        generatedFiles.Add(appConfPath);

        return generatedFiles;
    }

    private static void WriteIfChanged(string filePath, string newContent)
    {
        if (File.Exists(filePath))
        {
            var existingContent = File.ReadAllText(filePath, Encoding.UTF8);
            if (string.Equals(existingContent, newContent, StringComparison.Ordinal))
            {
                return; // Content is identical; avoid touching file timestamp
            }
        }
        File.WriteAllText(filePath, newContent, Encoding.UTF8);
    }
}
