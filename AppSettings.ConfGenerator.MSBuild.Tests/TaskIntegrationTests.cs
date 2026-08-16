using System;
using System.IO;
using Xunit;

namespace AppSettings.ConfGenerator.MSBuild.Tests;

public class TaskIntegrationTests : IDisposable
{
    private readonly string _tempDir;

    public TaskIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "ConfGenTaskTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }
        catch
        {
            // Ignore
        }
    }

    [Fact]
    public void Task_WhenNoSchemaFileExists_ReturnsTrueAndSkips()
    {
        var engine = new MockBuildEngine();
        var task = new GenerateAppConfTask
        {
            BuildEngine = engine,
            ProjectDirectory = _tempDir,
            RootNamespace = "TestProject"
        };

        var success = task.Execute();
        Assert.True(success);
        Assert.Empty(engine.Errors);
        Assert.False(Directory.Exists(Path.Combine(_tempDir, "Conf")));
    }

    [Fact]
    public void Task_WhenSchemaAndSettingsValid_GeneratesFilesAndReturnsTrue()
    {
        var appSettingsDir = Path.Combine(_tempDir, "AppSettings");
        Directory.CreateDirectory(appSettingsDir);

        File.WriteAllText(Path.Combine(appSettingsDir, "settings.schema.json"), """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "properties": {
            "$schema": { "const": "./settings.schema.json" },
            "ServiceName": { "type": "string" }
          },
          "required": ["$schema", "ServiceName"],
          "additionalProperties": false
        }
        """);

        File.WriteAllText(Path.Combine(appSettingsDir, "dev.settings.json"), """
        {
          "$schema": "./settings.schema.json",
          "ServiceName": "TestService"
        }
        """);

        var engine = new MockBuildEngine();
        var task = new GenerateAppConfTask
        {
            BuildEngine = engine,
            ProjectDirectory = _tempDir,
            RootNamespace = "TestProject"
        };

        var success = task.Execute();
        Assert.True(success);
        Assert.Empty(engine.Errors);

        var confDir = Path.Combine(_tempDir, "Conf");
        Assert.True(File.Exists(Path.Combine(confDir, "AppConf.cs")));
        Assert.NotNull(task.GeneratedFiles);
        Assert.NotEmpty(task.GeneratedFiles!);
    }

    [Fact]
    public void Task_WhenSchemaInvalid_ReturnsFalseAndLogsError()
    {
        var appSettingsDir = Path.Combine(_tempDir, "AppSettings");
        Directory.CreateDirectory(appSettingsDir);

        File.WriteAllText(Path.Combine(appSettingsDir, "settings.schema.json"), "{ invalid-json ");

        var engine = new MockBuildEngine();
        var task = new GenerateAppConfTask
        {
            BuildEngine = engine,
            ProjectDirectory = _tempDir,
            RootNamespace = "TestProject"
        };

        var success = task.Execute();
        Assert.False(success);
        Assert.NotEmpty(engine.Errors);
    }

    [Fact]
    public void Task_WhenSettingsFileFailsSchemaValidation_ReturnsFalseAndLogsError()
    {
        var appSettingsDir = Path.Combine(_tempDir, "AppSettings");
        Directory.CreateDirectory(appSettingsDir);

        File.WriteAllText(Path.Combine(appSettingsDir, "settings.schema.json"), """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "properties": {
            "$schema": { "const": "./settings.schema.json" },
            "ServiceName": { "type": "string" }
          },
          "required": ["$schema", "ServiceName"],
          "additionalProperties": false
        }
        """);

        File.WriteAllText(Path.Combine(appSettingsDir, "dev.settings.json"), """
        {
          "$schema": "./settings.schema.json",
          "UnknownField": 123
        }
        """);

        var engine = new MockBuildEngine();
        var task = new GenerateAppConfTask
        {
            BuildEngine = engine,
            ProjectDirectory = _tempDir,
            RootNamespace = "TestProject"
        };

        var success = task.Execute();
        Assert.False(success);
        Assert.NotEmpty(engine.Errors);
    }
}
