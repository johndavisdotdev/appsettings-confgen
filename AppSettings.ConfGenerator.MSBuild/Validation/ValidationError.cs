namespace AppSettings.ConfGenerator.MSBuild.Validation;

public class ValidationError
{
    public string FilePath { get; }
    public int LineNumber { get; }
    public int ColumnNumber { get; }
    public string Message { get; }

    public ValidationError(string filePath, int lineNumber, int columnNumber, string message)
    {
        FilePath = filePath;
        LineNumber = lineNumber;
        ColumnNumber = columnNumber;
        Message = message;
    }

    public override string ToString() =>
        $"{FilePath}({LineNumber},{ColumnNumber}): {Message}";
}
