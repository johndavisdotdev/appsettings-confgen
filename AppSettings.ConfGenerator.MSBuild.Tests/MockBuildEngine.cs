using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Build.Framework;

namespace AppSettings.ConfGenerator.MSBuild.Tests;

public class MockBuildEngine : IBuildEngine
{
    public List<BuildErrorEventArgs> Errors { get; } = new List<BuildErrorEventArgs>();
    public List<BuildWarningEventArgs> Warnings { get; } = new List<BuildWarningEventArgs>();
    public List<BuildMessageEventArgs> Messages { get; } = new List<BuildMessageEventArgs>();
    public List<CustomBuildEventArgs> CustomEvents { get; } = new List<CustomBuildEventArgs>();

    public bool ContinueOnError => false;
    public int LineNumberOfTaskNode => 0;
    public int ColumnNumberOfTaskNode => 0;
    public string ProjectFileOfTaskNode => string.Empty;

    public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs) => true;

    public void LogCustomEvent(CustomBuildEventArgs e) => CustomEvents.Add(e);

    public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);

    public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e);

    public void LogWarningEvent(BuildWarningEventArgs e) => Warnings.Add(e);
}
