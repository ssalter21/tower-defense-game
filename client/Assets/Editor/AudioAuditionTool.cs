using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace View.Editor
{
    public static class AudioAuditionTool
    {
        public const string LogPrefix = "[audio] ";

        public const string FolderArgument = "-auditionFolder";

        public static void Run()
        {
            string folder = FolderFrom(Environment.GetCommandLineArgs());
            var clock = Stopwatch.StartNew();
            string table = AudioAudition.Run(folder);

            foreach (string line in table.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                UnityEngine.Debug.Log(LogPrefix + line.TrimEnd('\r'));
            }

            UnityEngine.Debug.Log(LogPrefix + "rendered into " + folder + " in " + clock.ElapsedMilliseconds + " ms");
        }

        public static string FolderFrom(string[] arguments)
        {
            for (int index = 0; index + 1 < arguments.Length; index++)
            {
                if (arguments[index] == FolderArgument)
                {
                    return Path.GetFullPath(arguments[index + 1]);
                }
            }

            return Path.Combine(Path.GetTempPath(), "tower-defense-audio");
        }
    }
}
