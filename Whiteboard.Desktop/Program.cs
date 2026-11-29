using System;
using osu.Framework;
using osu.Framework.Platform;
using Whiteboard.App;

namespace Whiteboard.Desktop
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            using GameHost host = Host.GetSuitableDesktopHost("Whiteboard");
            host.Run(new WhiteboardGame());
        }
    }
}
