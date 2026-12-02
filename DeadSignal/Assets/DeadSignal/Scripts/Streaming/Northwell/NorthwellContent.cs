using System;
using UnityEngine;

namespace DeadSignal.Streaming
{
    [CreateAssetMenu(menuName = "DeadSignal/Northwell Content")]
    public sealed class NorthwellContent : ScriptableObject
    {
        [Serializable]
        public struct File
        {
            public string path;
            public bool folder;
            [TextArea] public string contents;
        }

        [Serializable]
        public struct Page
        {
            public string address, title;
            [TextArea] public string body;
        }

        [Serializable]
        public struct Reply
        {
            public string contact;
            public string keyword;
            [TextArea] public string text;
            [Min(.1f)] public float delay;
        }

        [Serializable]
        public struct Command
        {
            public string command;
            [TextArea] public string response;
        }

        public File[] files = Array.Empty<File>();
        public Page[] pages = Array.Empty<Page>();
        public Reply[] replies = Array.Empty<Reply>();
        public Command[] terminalCommands = Array.Empty<Command>();
    }
}
