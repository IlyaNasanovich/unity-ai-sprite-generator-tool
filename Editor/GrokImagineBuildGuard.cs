using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GrokImagine
{
    public sealed class GrokImagineBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder
        {
            get { return 0; }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            var hits = Directory.GetFiles(
                Application.dataPath,
                GrokImagineKeys.FileName,
                SearchOption.AllDirectories);
            if (hits.Length == 0)
            {
                return;
            }

            throw new BuildFailedException(
                "internal_keys.json is inside Assets, so a player build would ship the Grok API token. Move it to the Unity project root, next to the Assets folder.");
        }
    }
}
