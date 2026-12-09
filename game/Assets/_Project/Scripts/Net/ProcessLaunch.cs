using System;
using UnityEngine;

namespace HexFall.Net
{
    // What this process was launched to do, read once from the real command line.
    //
    // Whether the process is a dedicated server cannot be read from the arguments, so it is detected here:
    //  - UNITY_SERVER is defined by Unity when building for the Dedicated Server platform
    //    (StandaloneBuildSubtarget.Server), so such a build is always the match server.
    //  - Application.isBatchMode is true for a desktop headless run (-batchmode -nographics). The editor also runs in
    //    batch mode for automated test runs, so it is excluded: there only an explicit -server counts.
    public static class ProcessLaunch
    {
        private static ServerLaunchOptions _current;

        public static ServerLaunchOptions Current =>
            _current ??= ServerLaunchOptions.Parse(Environment.GetCommandLineArgs(), IsDedicatedProcess);

        public static bool IsDedicatedProcess
        {
            get
            {
#if UNITY_SERVER
                return true;
#else
                return Application.isBatchMode && !Application.isEditor;
#endif
            }
        }
    }
}
