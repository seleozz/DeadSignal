using TMPro;
using UnityEngine;

namespace DeadSignal.Streaming
{
    [CreateAssetMenu(menuName = "DeadSignal/Northwell Style")]
    public sealed class NorthwellSkin : ScriptableObject
    {
        public TMP_FontAsset font;
        public TMP_FontAsset terminalFont;
        public Texture2D lockWallpaper;
        public Texture2D desktopWallpaper;
        public NorthwellWindow windowPrefab;
        public Color graphite = new Color32(36, 36, 36, 255);
        public Color deep = new Color32(24, 24, 24, 255);
        public Color surface = new Color32(48, 48, 48, 255);
        public Color text = new Color32(222, 218, 210, 255);
        public Color muted = new Color32(179, 173, 163, 255);
        public Color accent = new Color32(232, 117, 36, 255);
        public Color edge = new Color32(83, 77, 70, 255);
        public Color success = new Color32(151, 181, 133, 255);
        public AudioClip startup, unlock, click, open, close, message, notification, donation, tick, result, error, shutdown;
    }
}
