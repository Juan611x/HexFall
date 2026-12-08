using System;

namespace HexFall.Editor.Build
{
    /// <summary>Command line parsing shared by every builder.</summary>
    public static class BuildArguments
    {
        public const string OutputArgument = "-buildOutput";

        public static string ResolveOutputPath(string[] commandLineArgs, string defaultPath)
        {
            if (commandLineArgs == null)
            {
                return defaultPath;
            }

            var index = Array.IndexOf(commandLineArgs, OutputArgument);
            if (index < 0 || index + 1 >= commandLineArgs.Length)
            {
                return defaultPath;
            }

            var value = commandLineArgs[index + 1];
            return string.IsNullOrWhiteSpace(value) ? defaultPath : value;
        }
    }
}
