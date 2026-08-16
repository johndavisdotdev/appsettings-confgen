using System;
using System.Text;
using System.Text.Json.Nodes;

namespace AppSettings.ConfGenerator.MSBuild.Generator;

public static class TypeMapper
{
    public static (string TypeName, bool IsValueType, string? RefName) MapType(JsonObject propertySchema)
    {
        // 1. Check for $ref
        if (propertySchema.TryGetPropertyValue("$ref", out var refNode) && refNode != null)
        {
            var refStr = refNode.GetValue<string>()?.Trim();
            if (!string.IsNullOrEmpty(refStr))
            {
                var defName = ExtractDefinitionName(refStr);
                return (defName, false, defName);
            }
        }

        // 2. Check for type keyword
        string? typeStr = null;
        if (propertySchema.TryGetPropertyValue("type", out var typeNode) && typeNode != null)
        {
            if (typeNode is JsonValue)
            {
                typeStr = typeNode.GetValue<string>()?.ToLowerInvariant();
            }
        }

        // 3. Check for format keyword
        string? formatStr = null;
        if (propertySchema.TryGetPropertyValue("format", out var formatNode) && formatNode != null)
        {
            formatStr = formatNode.GetValue<string>()?.ToLowerInvariant();
        }

        switch (typeStr)
        {
            case "string":
                if (formatStr == "date-time")
                    return ("DateTimeOffset", true, null);
                if (formatStr == "uuid" || formatStr == "guid")
                    return ("Guid", true, null);
                return ("string", false, null);

            case "integer":
                switch (formatStr)
                {
                    case "byte":
                    case "uint8":
                        return ("byte", true, null);
                    case "sbyte":
                    case "int8":
                        return ("sbyte", true, null);
                    case "int16":
                    case "short":
                        return ("short", true, null);
                    case "uint16":
                    case "ushort":
                    case "ushort16":
                        return ("ushort", true, null);
                    case "uint32":
                    case "uint":
                        return ("uint", true, null);
                    case "int64":
                    case "long":
                        return ("long", true, null);
                    case "uint64":
                    case "ulong":
                        return ("ulong", true, null);
                    case "int32":
                    case "int":
                    default:
                        return ("int", true, null);
                }

            case "number":
                switch (formatStr)
                {
                    case "ushort16":
                    case "uint16":
                    case "ushort":
                        return ("ushort", true, null);
                    case "int16":
                    case "short":
                        return ("short", true, null);
                    case "int32":
                    case "int":
                        return ("int", true, null);
                    case "int64":
                    case "long":
                        return ("long", true, null);
                    case "float":
                    case "single":
                        return ("float", true, null);
                    case "decimal":
                        return ("decimal", true, null);
                    case "double":
                    default:
                        return ("double", true, null);
                }

            case "boolean":
                return ("bool", true, null);

            case "array":
                if (propertySchema.TryGetPropertyValue("items", out var itemsNode) && itemsNode is JsonObject itemObj)
                {
                    var (itemType, _, itemRef) = MapType(itemObj);
                    return ($"List<{itemType}>", false, itemRef);
                }
                return ("List<string>", false, null);

            case "object":
                if (propertySchema.TryGetPropertyValue("additionalProperties", out var addPropsNode) && addPropsNode is JsonObject addPropsObj)
                {
                    var (valType, _, valRef) = MapType(addPropsObj);
                    return ($"Dictionary<string, {valType}>", false, valRef);
                }
                return ("Dictionary<string, object>", false, null);

            default:
                // Fallback: check if enum is present
                if (propertySchema.ContainsKey("enum"))
                {
                    return ("string", false, null);
                }
                return ("string", false, null);
        }
    }

    public static string ExtractDefinitionName(string? refString)
    {
        if (string.IsNullOrEmpty(refString))
            return "Object";

        // e.g. "#/$defs/ElevenLabsConf" or "#/definitions/ElevenLabsConf"
        var lastSlash = refString!.LastIndexOf('/');
        if (lastSlash >= 0 && lastSlash < refString.Length - 1)
        {
            return refString.Substring(lastSlash + 1);
        }

        var lastHash = refString.LastIndexOf('#');
        if (lastHash >= 0 && lastHash < refString.Length - 1)
        {
            return refString.Substring(lastHash + 1);
        }

        return refString;
    }

    public static string ToPascalCase(string name)
    {
        if (string.IsNullOrEmpty(name))
            return name;

        name = name.TrimStart('$');
        if (string.IsNullOrEmpty(name))
            return "Schema";

        var parts = name.Split(new[] { '_', '-', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return name;

        var sb = new StringBuilder();
        foreach (var part in parts)
        {
            if (part.Length == 1)
            {
                sb.Append(char.ToUpperInvariant(part[0]));
            }
            else
            {
                sb.Append(char.ToUpperInvariant(part[0]));
                sb.Append(part.Substring(1));
            }
        }
        return sb.ToString();
    }
}
