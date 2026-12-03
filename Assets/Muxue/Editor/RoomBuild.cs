using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System;
using System.IO;

namespace PetGirlClub.Editor
{
    public static class RoomBuild
    {
        [MenuItem("Pet Girl Club/Build Web Player")]
        public static void BuildWeb()
        {
            PlayerSettings.productName = "墨雪";
            PlayerSettings.companyName = "Pet Girl Club";
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.template = "PROJECT:Muxue";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            string output = Environment.GetEnvironmentVariable("MUXUE_WEB_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = Path.GetFullPath("Builds/Web");
            var result = BuildPipeline.BuildPlayer(new[] {"Assets/Muxue/Scenes/GoRoom.unity"}, output, BuildTarget.WebGL, BuildOptions.None);
            if(result.summary.result != BuildResult.Succeeded) throw new Exception("Web player build failed: "+result.summary.result);
            Debug.Log("Web player built in "+output);
        }
    }
}
