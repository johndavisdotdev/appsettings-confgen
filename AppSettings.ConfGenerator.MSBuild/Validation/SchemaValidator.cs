using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Json.Schema;

namespace AppSettings.ConfGenerator.MSBuild.Validation;

public static class SchemaValidator
{
    public static ValidationResult ValidateSchemaFile(string schemaPath)
    {
        if (!File.Exists(schemaPath))
        {
            return ValidationResult.Failure(new ValidationError(schemaPath, 1, 1, $"Schema file not found at '{schemaPath}'."));
        }

        string schemaText;
        try
        {
            schemaText = File.ReadAllText(schemaPath);
        }
        catch (Exception ex)
        {
            return ValidationResult.Failure(new ValidationError(schemaPath, 1, 1, $"Failed to read schema file: {ex.Message}"));
        }

        if (string.IsNullOrWhiteSpace(schemaText))
        {
            return ValidationResult.Failure(new ValidationError(schemaPath, 1, 1, "Schema file is empty."));
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(schemaText);
        }
        catch (JsonException ex)
        {
            return ValidationResult.Failure(new ValidationError(
                schemaPath,
                (int)(ex.LineNumber ?? 1),
                (int)(ex.BytePositionInLine ?? 1),
                $"Invalid JSON in schema file: {ex.Message}"));
        }

        using (doc)
        {
            JsonSchema schema;
            try
            {
                schema = JsonSchema.FromText(schemaText);
            }
            catch (Exception ex)
            {
                return ValidationResult.Failure(new ValidationError(schemaPath, 1, 1, $"Invalid JSON Schema: {ex.Message}"));
            }

            // Meta-schema validation if $schema is specified
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("$schema", out var schemaProp) &&
                schemaProp.ValueKind == JsonValueKind.String)
            {
                var schemaUri = schemaProp.GetString()?.Trim();
                JsonSchema? metaSchema = null;

                if (schemaUri != null)
                {
                    if (schemaUri.Contains("2020-12"))
                        metaSchema = MetaSchemas.Draft202012;
                    else if (schemaUri.Contains("2019-09"))
                        metaSchema = MetaSchemas.Draft201909;
                    else if (schemaUri.Contains("draft-07"))
                        metaSchema = MetaSchemas.Draft7;
                    else if (schemaUri.Contains("draft-06"))
                        metaSchema = MetaSchemas.Draft6;
                }

                if (metaSchema != null)
                {
                    var metaResult = metaSchema.Evaluate(doc.RootElement, new EvaluationOptions
                    {
                        OutputFormat = OutputFormat.List
                    });

                    if (!metaResult.IsValid)
                    {
                        var errors = new List<ValidationError>();
                        ExtractErrors(schemaPath, metaResult, errors);
                        if (errors.Count > 0)
                        {
                            return ValidationResult.Failure(errors);
                        }
                    }
                }
            }

            return ValidationResult.Success(schema);
        }
    }

    public static ValidationResult ValidateSettingsFile(string jsonFilePath, JsonSchema schema, string schemaFileName)
    {
        if (!File.Exists(jsonFilePath))
        {
            return ValidationResult.Failure(new ValidationError(jsonFilePath, 1, 1, $"Settings file not found at '{jsonFilePath}'."));
        }

        string jsonText;
        try
        {
            jsonText = File.ReadAllText(jsonFilePath);
        }
        catch (Exception ex)
        {
            return ValidationResult.Failure(new ValidationError(jsonFilePath, 1, 1, $"Failed to read settings file: {ex.Message}"));
        }

        if (string.IsNullOrWhiteSpace(jsonText))
        {
            return ValidationResult.Success();
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(jsonText);
        }
        catch (JsonException ex)
        {
            return ValidationResult.Failure(new ValidationError(
                jsonFilePath,
                (int)(ex.LineNumber ?? 1),
                (int)(ex.BytePositionInLine ?? 1),
                $"JSON syntax error: {ex.Message}"));
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return ValidationResult.Success();
            }

            if (!doc.RootElement.TryGetProperty("$schema", out var schemaProp) ||
                schemaProp.ValueKind != JsonValueKind.String)
            {
                // Not declaring $schema, ignore per requirements
                return ValidationResult.Success();
            }

            var schemaDeclaration = schemaProp.GetString()?.Trim();
            var expectedRel1 = $"./{schemaFileName}";
            var expectedRel2 = schemaFileName;
            var expectedRel3 = "./settings.schema.json";

            if (!string.Equals(schemaDeclaration, expectedRel1, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(schemaDeclaration, expectedRel2, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(schemaDeclaration, expectedRel3, StringComparison.OrdinalIgnoreCase))
            {
                // Declaring a different schema, ignore
                return ValidationResult.Success();
            }

            var evalOptions = new EvaluationOptions
            {
                OutputFormat = OutputFormat.List
            };

            var evalResults = schema.Evaluate(doc.RootElement, evalOptions);
            if (evalResults.IsValid)
            {
                return ValidationResult.Success();
            }

            var errors = new List<ValidationError>();
            ExtractErrors(jsonFilePath, evalResults, errors);
            if (errors.Count == 0)
            {
                errors.Add(new ValidationError(jsonFilePath, 1, 1, "Settings file failed JSON schema validation."));
            }

            return ValidationResult.Failure(errors);
        }
    }

    private static void ExtractErrors(string filePath, EvaluationResults results, List<ValidationError> errors)
    {
        if (results.Errors != null && results.Errors.Count > 0)
        {
            foreach (var kvp in results.Errors)
            {
                var loc = results.InstanceLocation.ToString();
                var locationStr = string.IsNullOrEmpty(loc) ? "/" : loc;
                errors.Add(new ValidationError(
                    filePath,
                    1,
                    1,
                    $"JSON Schema validation error at '{locationStr}': {kvp.Value} (keyword: {kvp.Key})"
                ));
            }
        }

        if (results.Details != null)
        {
            foreach (var detail in results.Details)
            {
                ExtractErrors(filePath, detail, errors);
            }
        }
    }
}
