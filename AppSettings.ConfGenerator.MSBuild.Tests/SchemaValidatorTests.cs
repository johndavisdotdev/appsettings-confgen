using System;
using System.IO;
using AppSettings.ConfGenerator.MSBuild.Validation;
using Xunit;

namespace AppSettings.ConfGenerator.MSBuild.Tests;

public class SchemaValidatorTests : IDisposable
{
    private readonly string _tempDir;

    public SchemaValidatorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "ConfGenTests_" + Guid.NewGuid().ToString("N"));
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
            // Ignore cleanup errors
        }
    }

    [Fact]
    public void ValidateSchemaFile_WithValidDraft2020Schema_Succeeds()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, """
        {
            "$schema": "https://json-schema.org/draft/2020-12/schema",
            "title": "Test Settings",
            "type": "object",
            "properties": {
                "Port": { "type": "integer", "format": "int32" }
            },
            "required": ["Port"]
        }
        """);

        var result = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.True(result.IsValid);
        Assert.NotNull(result.Schema);
    }

    [Fact]
    public void ValidateSchemaFile_WithInvalidJson_Fails()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, "{ invalid json: true ");

        var result = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void ValidateSettingsFile_MatchingSchema_ValidJson_Succeeds()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, """
        {
            "$schema": "https://json-schema.org/draft/2020-12/schema",
            "type": "object",
            "properties": {
                "$schema": { "const": "./settings.schema.json" },
                "Port": { "type": "integer" }
            },
            "required": ["$schema", "Port"],
            "additionalProperties": false
        }
        """);

        var schemaResult = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.True(schemaResult.IsValid);

        var settingsPath = Path.Combine(_tempDir, "appsettings.json");
        File.WriteAllText(settingsPath, """
        {
            "$schema": "./settings.schema.json",
            "Port": 5000
        }
        """);

        var settingsResult = SchemaValidator.ValidateSettingsFile(settingsPath, schemaResult.Schema!, "settings.schema.json");
        Assert.True(settingsResult.IsValid);
    }

    [Fact]
    public void ValidateSettingsFile_MatchingSchema_WithSchemaViolation_Fails()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, """
        {
            "$schema": "https://json-schema.org/draft/2020-12/schema",
            "type": "object",
            "properties": {
                "$schema": { "const": "./settings.schema.json" },
                "Port": { "type": "integer" }
            },
            "required": ["$schema", "Port"],
            "additionalProperties": false
        }
        """);

        var schemaResult = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.True(schemaResult.IsValid);

        // Missing required Port and has unknown ExtraProp
        var settingsPath = Path.Combine(_tempDir, "appsettings.json");
        File.WriteAllText(settingsPath, """
        {
            "$schema": "./settings.schema.json",
            "ExtraProp": "bad"
        }
        """);

        var settingsResult = SchemaValidator.ValidateSettingsFile(settingsPath, schemaResult.Schema!, "settings.schema.json");
        Assert.False(settingsResult.IsValid);
        Assert.NotEmpty(settingsResult.Errors);
    }

    [Fact]
    public void ValidateSettingsFile_WithoutSchemaDeclaration_IsIgnored()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, """
        {
            "$schema": "https://json-schema.org/draft/2020-12/schema",
            "type": "object",
            "properties": {
                "Port": { "type": "integer" }
            },
            "required": ["Port"]
        }
        """);

        var schemaResult = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.True(schemaResult.IsValid);

        // No $schema declaration - should be ignored per requirements
        var settingsPath = Path.Combine(_tempDir, "other.json");
        File.WriteAllText(settingsPath, """
        {
            "SomeOther": "data"
        }
        """);

        var settingsResult = SchemaValidator.ValidateSettingsFile(settingsPath, schemaResult.Schema!, "settings.schema.json");
        Assert.True(settingsResult.IsValid);
    }
}
