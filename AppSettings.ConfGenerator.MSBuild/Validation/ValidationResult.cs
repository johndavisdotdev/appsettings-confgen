using System.Collections.Generic;
using Json.Schema;

namespace AppSettings.ConfGenerator.MSBuild.Validation;

public class ValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public List<ValidationError> Errors { get; } = new List<ValidationError>();
    public JsonSchema? Schema { get; set; }

    public static ValidationResult Success(JsonSchema? schema = null)
    {
        return new ValidationResult { Schema = schema };
    }

    public static ValidationResult Failure(ValidationError error)
    {
        var result = new ValidationResult();
        result.Errors.Add(error);
        return result;
    }

    public static ValidationResult Failure(IEnumerable<ValidationError> errors)
    {
        var result = new ValidationResult();
        result.Errors.AddRange(errors);
        return result;
    }
}
