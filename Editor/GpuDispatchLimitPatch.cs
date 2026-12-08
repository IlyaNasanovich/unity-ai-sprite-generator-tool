using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GrokImagine
{
    [InitializeOnLoad]
    static class GpuDispatchLimitPatch
    {
        static GpuDispatchLimitPatch()
        {
            EditorApplication.delayCall += Apply;
        }

        static void Apply()
        {
            try
            {
                var inference = FindInferenceRoot();
                if (inference == null)
                {
                    Debug.LogWarning("Grok Imagine: the Inference Engine package is not installed, so background removal cannot run on the GPU.");
                    return;
                }

                if (AlreadyPatched(inference))
                {
                    return;
                }

                var package = PackageInfo.FindForAssembly(typeof(GpuDispatchLimitPatch).Assembly);
                if (package == null || string.IsNullOrEmpty(package.resolvedPath))
                {
                    Debug.LogError("Grok Imagine: the package path could not be resolved, so the GPU dispatch limit was not applied.");
                    return;
                }

                var script = Path.Combine(package.resolvedPath, "Editor", "GpuDispatchLimitPatch.py");
                var python = File.Exists("/usr/bin/python3") ? "/usr/bin/python3" : "python3";
                var process = new Process();
                process.StartInfo = new ProcessStartInfo
                {
                    FileName = python,
                    Arguments = "\"" + script + "\" \"" + inference + "\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                process.Start();
                var stdout = process.StandardOutput.ReadToEnd();
                var stderr = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    Debug.LogError("Grok Imagine: the GPU dispatch limit could not be applied. " + stderr + stdout);
                    return;
                }

                Debug.Log("Grok Imagine: GPU dispatch limit applied. " + stdout.Trim());
                AssetDatabase.Refresh();
            }
            catch (Exception exception)
            {
                Debug.LogError("Grok Imagine: the GPU dispatch limit could not be applied. " + exception.Message);
            }
        }

        static bool AlreadyPatched(string inference)
        {
            var helper = Path.Combine(inference, "Runtime/Core/Backends/GPUCompute/CommandBufferHelper.cs");
            var compute = Path.Combine(inference, "Runtime/Core/Backends/GPUCompute/ComputeHelper.cs");
            var backend = Path.Combine(inference, "Runtime/Core/Backends/GPUCompute/GPUCompute.cs");
            var pool = Path.Combine(inference, "Runtime/Core/Resources/Sentis/ComputeShaders/Pool.compute");
            if (!File.Exists(helper) || !File.Exists(compute) || !File.Exists(backend) || !File.Exists(pool))
            {
                return false;
            }

            return File.ReadAllText(helper).Contains("DispatchWithinLimit")
                && File.ReadAllText(compute).Contains("DispatchWithinLimit")
                && File.ReadAllText(backend).Contains("DispatchWithinLimit")
                && File.ReadAllText(pool).Contains("_SentisGroupOffsetX");
        }

        static string FindInferenceRoot()
        {
            var cache = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/PackageCache"));
            if (!Directory.Exists(cache))
            {
                return null;
            }

            var matches = Directory.GetDirectories(cache, "com.unity.ai.inference@*");
            return matches.Length == 0 ? null : matches[0];
        }
    }
}
