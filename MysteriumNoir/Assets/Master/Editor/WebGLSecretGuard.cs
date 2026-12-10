using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public class WebGLSecretGuard : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.WebGL)
            return;

        foreach (string path in Directory.EnumerateFiles(Application.dataPath, "*", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFileName(path), "api-key.json", StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Remove api-key.json from Assets before building WebGL. Use the server-side AI proxy.");
        }
    }
}
