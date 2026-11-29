using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HollowCrownSubmission
{
    public static void Validate()
    {
        string[] required = { "Level_1", "Level_2", "Level_3", "Level_3_Instruction" };
        foreach (string name in required)
            if (!EditorBuildSettings.scenes.Any(s => s.enabled && s.path.EndsWith("/" + name + ".unity")))
                throw new Exception("Missing enabled scene: " + name);
        foreach (var entry in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(component.gameObject) > 0)
                        throw new Exception("Missing script in " + entry.path + ": " + component.name);
        }
        Debug.Log("SUBMISSION VALIDATED: Levels 1-3 and UI scenes compile and contain no missing scripts.");
    }
    [MenuItem("Hollow Crown/Build Browser Game")]
    public static void Build()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = "Builds/Web", target = BuildTarget.WebGL
        });
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Browser build failed.");
    }
}
