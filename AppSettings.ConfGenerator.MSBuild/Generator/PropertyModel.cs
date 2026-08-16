namespace AppSettings.ConfGenerator.MSBuild.Generator;

public class PropertyModel
{
    public string JsonName { get; set; } = string.Empty;
    public string CSharpName { get; set; } = string.Empty;
    public string TypeName { get; set; } = string.Empty;
    public bool IsValueType { get; set; }
    public bool IsRequired { get; set; }
    public string? Description { get; set; }
    public string? ReferencedDefinitionName { get; set; }

    public string PropertyDeclaration
    {
        get
        {
            var requiredModifier = IsRequired ? "required " : "";
            var nullableSuffix = (!IsRequired) ? "?" : "";
            return $"public {requiredModifier}{TypeName}{nullableSuffix} {CSharpName} {{ get; set; }}";
        }
    }
}
