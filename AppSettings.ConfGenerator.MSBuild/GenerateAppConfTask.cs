using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AppSettings.ConfGenerator.MSBuild.Generator;
using AppSettings.ConfGenerator.MSBuild.Validation;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace AppSettings.ConfGenerator.MSBuild;

public class GenerateAppConfTask : Microsoft.Build.Utilities.Task
{
    static GenerateAppConfTask()
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveTaskAssembly;
    }

    private static Assembly? ResolveTaskAssembly(object sender, ResolveEventArgs args)
    {
        try
        {
            var requestedName = new AssemblyName(args.Name).Name;
            if (string.IsNullOrEmpty(requestedName))
                return null;

            var taskDir = Path.GetDirectoryName(typeof(GenerateAppConfTask).Assembly.Location);
            if (!string.IsNullOrEmpty(taskDir))
            {
                var candidate = Path.Combine(taskDir, requestedName + ".dll");
                if (File.Exists(candidate))
                {
                    return Assembly.LoadFrom(candidate);
                }
            }
        }
        catch
        {
            // Ignore resolution errors
        }
        return null;
    }

    [Required]
    public string ProjectDirectory { get; set; } = string.Empty;

    public string? RootNamespace { get; set; }

    public string? AppSettingsFolder { get; set; }

    public string? ConfFolder { get; set; }

    public string? SchemaFileName { get; set; }

    [Output]
    public ITaskItem[]? GeneratedFiles { get; set; }

    public override bool Execute()
    {
        try
        {
            return ExecuteCore();
        }
        catch (Exception ex)
        {
            Log.LogError($"[AppSettings.ConfGenerator] Unexpected failure: {ex.Message}\n{ex.StackTrace}");
            return false;
        }
    }

    private bool ExecuteCore()
    {
        if (string.IsNullOrWhiteSpace(ProjectDirectory))
        {
            Log.LogError("[AppSettings.ConfGenerator] ProjectDirectory property is required.");
            return false;
        }

        var appSettingsDir = Path.Combine(ProjectDirectory, AppSettingsFolder ?? "AppSettings");
        var schemaFileName = SchemaFileName ?? "settings.schema.json";
        var schemaPath = Path.Combine(appSettingsDir, schemaFileName);

        if (!File.Exists(schemaPath))
        {
            Log.LogMessage(MessageImportance.Low, $"[AppSettings.ConfGenerator] Schema file not found at '{schemaPath}'. Skipping AppSettings code generation.");
            return true;
        }

        Log.LogMessage(MessageImportance.Normal, $"[AppSettings.ConfGenerator] Validating schema file '{schemaPath}'...");

        // 1. Validate Schema File
        var schemaResult = SchemaValidator.ValidateSchemaFile(schemaPath);
        if (!schemaResult.IsValid)
        {
            foreach (var error in schemaResult.Errors)
            {
                Log.LogError(
                    subcategory: "SchemaValidation",
                    errorCode: "CONF001",
                    helpKeyword: null,
                    file: error.FilePath,
                    lineNumber: error.LineNumber,
                    columnNumber: error.ColumnNumber,
                    endLineNumber: error.LineNumber,
                    endColumnNumber: error.ColumnNumber,
                    message: error.Message
                );
            }
            return false;
        }

        var schema = schemaResult.Schema!;

        // 2. Validate all other .json files in AppSettings directory
        var jsonFiles = Directory.GetFiles(appSettingsDir, "*.json", SearchOption.TopDirectoryOnly);
        bool hasValidationErrors = false;

        foreach (var jsonFile in jsonFiles)
        {
            if (string.Equals(Path.GetFullPath(jsonFile), Path.GetFullPath(schemaPath), StringComparison.OrdinalIgnoreCase))
                continue;

            var settingsResult = SchemaValidator.ValidateSettingsFile(jsonFile, schema, schemaFileName);
            if (!settingsResult.IsValid)
            {
                hasValidationErrors = true;
                foreach (var error in settingsResult.Errors)
                {
                    Log.LogError(
                        subcategory: "SettingsValidation",
                        errorCode: "CONF002",
                        helpKeyword: null,
                        file: error.FilePath,
                        lineNumber: error.LineNumber,
                        columnNumber: error.ColumnNumber,
                        endLineNumber: error.LineNumber,
                        endColumnNumber: error.ColumnNumber,
                        message: error.Message
                    );
                }
            }
        }

        if (hasValidationErrors)
        {
            Log.LogError("[AppSettings.ConfGenerator] AppSettings JSON validation failed. See error messages above.");
            return false;
        }

        // 3. Autogenerate C# configuration classes in Conf directory
        var confDir = Path.Combine(ProjectDirectory, ConfFolder ?? "Conf");
        var rootNs = !string.IsNullOrWhiteSpace(RootNamespace) ? RootNamespace! : "App";
        var confNamespace = rootNs.EndsWith(".Conf") ? rootNs : $"{rootNs}.Conf";

        Log.LogMessage(MessageImportance.Normal, $"[AppSettings.ConfGenerator] Generating configuration classes in '{confDir}' with namespace '{confNamespace}'...");

        var generatedPaths = CodeGenerator.Generate(schemaPath, schema, confDir, confNamespace);

        var taskItems = new List<ITaskItem>();
        foreach (var path in generatedPaths)
        {
            taskItems.Add(new TaskItem(path));
            Log.LogMessage(MessageImportance.Normal, $"[AppSettings.ConfGenerator] Generated '{path}'");
        }
        GeneratedFiles = taskItems.ToArray();

        return true;
    }
}
