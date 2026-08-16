using System;
using System.IO;
using AppSettings.ConfGenerator.MSBuild.Generator;
using AppSettings.ConfGenerator.MSBuild.Validation;
using Xunit;

namespace AppSettings.ConfGenerator.MSBuild.Tests;

public class CodeGeneratorTests : IDisposable
{
    private readonly string _tempDir;

    public CodeGeneratorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "ConfGenCodeTests_" + Guid.NewGuid().ToString("N"));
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
    public void Generate_WithBeatsApiSchema_GeneratesAppConfAndReferencedClasses()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, """
        {
          "$id": "https://rhiannon.build/schemas/beats/appsettings.json",
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "AppSettings Schema for Beats.Api",
          "type": "object",
          "additionalProperties": false,
          "$defs": {
            "ElevenLabsConf": {
              "type": "object",
              "properties": {
                "ApiKey": { "type": "string" },
                "Endpoint": { "type": "string", "format": "uri" },
                "VoiceCollectionId": { "type": "string" }
              },
              "required": ["ApiKey", "Endpoint", "VoiceCollectionId"],
              "additionalProperties": false
            },
            "LlamaConf": {
              "type": "object",
              "properties": {
                "ApiKey": { "type": "string" }
              },
              "required": ["ApiKey"],
              "additionalProperties": false
            },
            "WorkflowConf": {
              "type": "object",
              "properties": {
                "MachineArn": { "type": "string" },
                "StartLlamaActivity": { "type": "string" },
                "RefreshLlamaActivity": { "type": "string" }
              },
              "required": ["MachineArn", "StartLlamaActivity", "RefreshLlamaActivity"],
              "additionalProperties": false
            },
            "StorageConf": {
              "type": "object",
              "properties": {
                "DocumentStorageBucket": { "type": "string" }
              },
              "required": ["DocumentStorageBucket"],
              "additionalProperties": false
            }
          },
          "properties": {
            "$schema": { "const": "./settings.schema.json" },
            "ElevenLabs": { "$ref": "#/$defs/ElevenLabsConf" },
            "Llama": { "$ref": "#/$defs/LlamaConf" },
            "Workflow": { "$ref": "#/$defs/WorkflowConf" },
            "Storage": { "$ref": "#/$defs/StorageConf" },
            "Port": { "type": "number", "format": "ushort16" }
          },
          "required": ["$schema", "Port", "Llama", "ElevenLabs", "Storage", "Workflow"]
        }
        """);

        var schemaResult = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.True(schemaResult.IsValid);

        var confDir = Path.Combine(_tempDir, "Conf");
        var generatedFiles = CodeGenerator.Generate(schemaPath, schemaResult.Schema!, confDir, "Beats.Api.Conf");

        Assert.Contains(Path.Combine(confDir, "AppConf.cs"), generatedFiles);
        Assert.Contains(Path.Combine(confDir, "ElevenLabsConf.cs"), generatedFiles);
        Assert.Contains(Path.Combine(confDir, "LlamaConf.cs"), generatedFiles);
        Assert.Contains(Path.Combine(confDir, "WorkflowConf.cs"), generatedFiles);
        Assert.Contains(Path.Combine(confDir, "StorageConf.cs"), generatedFiles);

        var appConfContent = File.ReadAllText(Path.Combine(confDir, "AppConf.cs"));
        Assert.Contains("namespace Beats.Api.Conf;", appConfContent);
        Assert.Contains("public class AppConf", appConfContent);
        Assert.Contains("public required ElevenLabsConf ElevenLabs { get; set; }", appConfContent);
        Assert.Contains("public required LlamaConf Llama { get; set; }", appConfContent);
        Assert.Contains("public required WorkflowConf Workflow { get; set; }", appConfContent);
        Assert.Contains("public required StorageConf Storage { get; set; }", appConfContent);
        Assert.Contains("public required ushort Port { get; set; }", appConfContent);
        Assert.DoesNotContain("$schema", appConfContent);

        var elevenLabsContent = File.ReadAllText(Path.Combine(confDir, "ElevenLabsConf.cs"));
        Assert.Contains("public class ElevenLabsConf", elevenLabsContent);
        Assert.Contains("public required string ApiKey { get; set; }", elevenLabsContent);
        Assert.Contains("public required string Endpoint { get; set; }", elevenLabsContent);
        Assert.Contains("public required string VoiceCollectionId { get; set; }", elevenLabsContent);
    }

    [Fact]
    public void Generate_HandlesOptionalPropertiesAndDescriptions()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "properties": {
            "api_key": {
              "type": "string",
              "description": "The secret API key.\nDo not share."
            },
            "retry_count": {
              "type": "integer"
            }
          },
          "required": ["api_key"]
        }
        """);

        var schemaResult = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.True(schemaResult.IsValid);

        var confDir = Path.Combine(_tempDir, "Conf");
        CodeGenerator.Generate(schemaPath, schemaResult.Schema!, confDir, "MyTestApp.Conf");

        var appConfContent = File.ReadAllText(Path.Combine(confDir, "AppConf.cs"));
        Assert.Contains("/// The secret API key.", appConfContent);
        Assert.Contains("/// Do not share.", appConfContent);
        Assert.Contains("[JsonPropertyName(\"api_key\")]", appConfContent);
        Assert.Contains("public required string ApiKey { get; set; }", appConfContent);
        Assert.Contains("[JsonPropertyName(\"retry_count\")]", appConfContent);
        Assert.Contains("public int? RetryCount { get; set; }", appConfContent);
    }

    [Fact]
    public void Generate_HandlesVariousDataTypesAndArrays()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "properties": {
            "IsActive": { "type": "boolean" },
            "TimeoutSeconds": { "type": "integer", "format": "int64" },
            "RateLimit": { "type": "number", "format": "double" },
            "CreatedAt": { "type": "string", "format": "date-time" },
            "InstanceId": { "type": "string", "format": "uuid" },
            "Tags": {
              "type": "array",
              "items": { "type": "string" }
            }
          },
          "required": ["IsActive", "TimeoutSeconds", "Tags"]
        }
        """);

        var schemaResult = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.True(schemaResult.IsValid);

        var confDir = Path.Combine(_tempDir, "Conf");
        CodeGenerator.Generate(schemaPath, schemaResult.Schema!, confDir, "DataTypes.Conf");

        var appConfContent = File.ReadAllText(Path.Combine(confDir, "AppConf.cs"));
        Assert.Contains("public required bool IsActive { get; set; }", appConfContent);
        Assert.Contains("public required long TimeoutSeconds { get; set; }", appConfContent);
        Assert.Contains("public double? RateLimit { get; set; }", appConfContent);
        Assert.Contains("public DateTimeOffset? CreatedAt { get; set; }", appConfContent);
        Assert.Contains("public Guid? InstanceId { get; set; }", appConfContent);
        Assert.Contains("public required List<string> Tags { get; set; }", appConfContent);
    }

    [Fact]
    public void Generate_WithMabinogiSchema_GeneratesStorageConf()
    {
        var schemaPath = Path.Combine(_tempDir, "settings.schema.json");
        File.WriteAllText(schemaPath, """
        {
          "$id": "https://rhiannon.build/schemas/mabinogi/appsettings.json",
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "AppSettings Schema for Mabinogi.IdentityServer",
          "type": "object",
          "additionalProperties": false,
          "$defs": {
            "StorageConf": {
              "type": "object",
              "properties": {
                "IdentityDynamoTableName": {
                  "type": "string"
                }
              },
              "required": ["IdentityDynamoTableName"],
              "additionalItems": false
            }
          },
          "properties": {
            "$schema": {
              "const": "./settings.schema.json"
            },
            "Storage": {
              "$ref": "#/$defs/StorageConf"
            }
          },
          "required": ["$schema", "Storage"]
        }
        """);

        var schemaResult = SchemaValidator.ValidateSchemaFile(schemaPath);
        Assert.True(schemaResult.IsValid);

        var confDir = Path.Combine(_tempDir, "Conf");
        var generatedFiles = CodeGenerator.Generate(schemaPath, schemaResult.Schema!, confDir, "Mabinogi.IdentityServer.Conf");

        Assert.Contains(Path.Combine(confDir, "AppConf.cs"), generatedFiles);
        Assert.Contains(Path.Combine(confDir, "StorageConf.cs"), generatedFiles);

        var storageContent = File.ReadAllText(Path.Combine(confDir, "StorageConf.cs"));
        Assert.Contains("namespace Mabinogi.IdentityServer.Conf;", storageContent);
        Assert.Contains("public class StorageConf", storageContent);
        Assert.Contains("public required string IdentityDynamoTableName { get; set; }", storageContent);
    }
}
