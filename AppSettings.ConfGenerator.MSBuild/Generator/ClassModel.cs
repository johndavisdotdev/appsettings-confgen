using System.Collections.Generic;

namespace AppSettings.ConfGenerator.MSBuild.Generator;

public class ClassModel
{
    public string ClassName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<PropertyModel> Properties { get; set; } = new List<PropertyModel>();
}
