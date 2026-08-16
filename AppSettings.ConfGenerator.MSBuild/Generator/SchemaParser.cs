using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;

namespace AppSettings.ConfGenerator.MSBuild.Generator;

public class SchemaParser
{
    private readonly string _schemaPath;

    public SchemaParser(string schemaPath)
    {
        _schemaPath = schemaPath;
    }

    public (ClassModel AppConfClass, List<ClassModel> DefinitionClasses) Parse()
    {
        var schemaText = File.ReadAllText(_schemaPath);
        var rootNode = JsonNode.Parse(schemaText) as JsonObject
            ?? throw new InvalidOperationException("Schema root must be a JSON object.");

        var defsMap = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);

        // Extract $defs
        if (rootNode.TryGetPropertyValue("$defs", out var defsNode) && defsNode is JsonObject defsObj)
        {
            foreach (var kvp in defsObj)
            {
                if (kvp.Value is JsonObject defObj)
                {
                    defsMap[kvp.Key] = defObj;
                }
            }
        }

        // Extract definitions (draft-07 and earlier)
        if (rootNode.TryGetPropertyValue("definitions", out var definitionsNode) && definitionsNode is JsonObject definitionsObj)
        {
            foreach (var kvp in definitionsObj)
            {
                if (kvp.Value is JsonObject defObj && !defsMap.ContainsKey(kvp.Key))
                {
                    defsMap[kvp.Key] = defObj;
                }
            }
        }

        // Parse root required properties
        var rootRequired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (rootNode.TryGetPropertyValue("required", out var requiredNode) && requiredNode is JsonArray reqArray)
        {
            foreach (var item in reqArray)
            {
                var val = item?.GetValue<string>();
                if (!string.IsNullOrEmpty(val))
                {
                    rootRequired.Add(val!);
                }
            }
        }

        // Parse root properties for AppConf
        var appConf = new ClassModel
        {
            ClassName = "AppConf",
            Description = GetDescription(rootNode)
        };

        var referencedDefNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (rootNode.TryGetPropertyValue("properties", out var propsNode) && propsNode is JsonObject propsObj)
        {
            foreach (var kvp in propsObj)
            {
                var propName = kvp.Key;
                if (propName.Equals("$schema", StringComparison.OrdinalIgnoreCase))
                {
                    // Skip $schema property in C# AppConf class
                    continue;
                }

                if (kvp.Value is JsonObject propSchema)
                {
                    var isRequired = rootRequired.Contains(propName);
                    var (typeName, isValueType, refName) = TypeMapper.MapType(propSchema);

                    if (!string.IsNullOrEmpty(refName))
                    {
                        referencedDefNames.Add(refName!);
                    }

                    var propModel = new PropertyModel
                    {
                        JsonName = propName,
                        CSharpName = TypeMapper.ToPascalCase(propName),
                        TypeName = typeName,
                        IsValueType = isValueType,
                        IsRequired = isRequired,
                        Description = GetDescription(propSchema),
                        ReferencedDefinitionName = refName
                    };

                    appConf.Properties.Add(propModel);
                }
            }
        }

        // Recursively resolve and parse all referenced definition classes
        var definitionClasses = new List<ClassModel>();
        var processedDefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>(referencedDefNames);

        while (queue.Count > 0)
        {
            var defName = queue.Dequeue();
            if (!processedDefs.Add(defName))
                continue;

            if (!defsMap.TryGetValue(defName, out var defSchema))
            {
                // Definition might not exist in $defs (or external ref)
                continue;
            }

            var defRequired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (defSchema.TryGetPropertyValue("required", out var defReqNode) && defReqNode is JsonArray defReqArray)
            {
                foreach (var item in defReqArray)
                {
                    var val = item?.GetValue<string>();
                    if (!string.IsNullOrEmpty(val))
                    {
                        defRequired.Add(val!);
                    }
                }
            }

            var defClass = new ClassModel
            {
                ClassName = TypeMapper.ToPascalCase(defName),
                Description = GetDescription(defSchema)
            };

            if (defSchema.TryGetPropertyValue("properties", out var defPropsNode) && defPropsNode is JsonObject defPropsObj)
            {
                foreach (var kvp in defPropsObj)
                {
                    var propName = kvp.Key;
                    if (propName.Equals("$schema", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (kvp.Value is JsonObject propSchema)
                    {
                        var isRequired = defRequired.Contains(propName);
                        var (typeName, isValueType, refName) = TypeMapper.MapType(propSchema);

                        if (!string.IsNullOrEmpty(refName) && !processedDefs.Contains(refName!))
                        {
                            queue.Enqueue(refName!);
                        }

                        var propModel = new PropertyModel
                        {
                            JsonName = propName,
                            CSharpName = TypeMapper.ToPascalCase(propName),
                            TypeName = typeName,
                            IsValueType = isValueType,
                            IsRequired = isRequired,
                            Description = GetDescription(propSchema),
                            ReferencedDefinitionName = refName
                        };

                        defClass.Properties.Add(propModel);
                    }
                }
            }

            definitionClasses.Add(defClass);
        }

        return (appConf, definitionClasses);
    }

    private static string? GetDescription(JsonObject obj)
    {
        if (obj.TryGetPropertyValue("description", out var descNode) && descNode != null)
        {
            return descNode.GetValue<string>();
        }
        return null;
    }
}
