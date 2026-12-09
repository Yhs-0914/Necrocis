using System;
using System.Reflection;
using UnityEditor;

namespace NecrocisEditor
{
    // Unity 6000.3.9f1's Game View sizing API is editor-internal.
    public static class CiliatedSoleGameViewChecks
    {
        public static void RunCards()
        {
            SetResolution();
            CardDescriptionChecks.Run();
        }

        internal static void SetResolution()
        {
            var args = Environment.GetCommandLineArgs();
            int width = ReadSize(args, "-soleWidth");
            int height = ReadSize(args, "-soleHeight");
            var editor = typeof(EditorWindow).Assembly;
            var sizes = editor.GetType("UnityEditor.GameViewSizes", true);
            var size = editor.GetType("UnityEditor.GameViewSize", true);
            var mode = editor.GetType("UnityEditor.GameViewSizeType", true);
            var singleton = sizes.BaseType.GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var getGroup = sizes.GetMethod("GetGroup");
            var standalone = Enum.Parse(getGroup.GetParameters()[0].ParameterType, "Standalone");
            var group = getGroup.Invoke(singleton, new[] { standalone });
            var groupType = group.GetType();
            var dimensions = Activator.CreateInstance(size,
                new[] { Enum.Parse(mode, "FixedResolution"), (object)width, height, "111 verification" });
            groupType.GetMethod("AddCustomSize").Invoke(group, new[] { dimensions });
            int index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
            var viewType = editor.GetType("UnityEditor.GameView", true);
            var view = EditorWindow.GetWindow(viewType);
            viewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SetValue(view, index);
            view.Focus();
            view.Repaint();
        }

        private static int ReadSize(string[] args, string option)
        {
            int index = Array.IndexOf(args, option);
            if (index < 0 || index + 1 >= args.Length || !int.TryParse(args[index + 1], out int value) || value <= 0)
                throw new ArgumentException("Provide a positive pixel size after " + option);
            return value;
        }
    }
}
