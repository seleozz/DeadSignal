using System;
using System.Diagnostics;
using UnityEngine;

namespace DeadSignal
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class ShelfClockDisplay : MonoBehaviour
    {
        private const int TextureWidth = 32;
        private const int TextureHeight = 8;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly Color32 LitPixel = new Color32(255, 255, 255, 255);
        private static readonly byte[,] DigitRows =
        {
            { 0b1111, 0b1001, 0b1001, 0b1001, 0b1001, 0b1001, 0b1111 },
            { 0b0110, 0b0010, 0b0010, 0b0010, 0b0010, 0b0010, 0b0111 },
            { 0b1111, 0b0001, 0b0001, 0b1111, 0b1000, 0b1000, 0b1111 },
            { 0b1111, 0b0001, 0b0001, 0b0111, 0b0001, 0b0001, 0b1111 },
            { 0b1001, 0b1001, 0b1001, 0b1111, 0b0001, 0b0001, 0b0001 },
            { 0b1111, 0b1000, 0b1000, 0b1111, 0b0001, 0b0001, 0b1111 },
            { 0b1111, 0b1000, 0b1000, 0b1111, 0b1001, 0b1001, 0b1111 },
            { 0b1111, 0b0001, 0b0010, 0b0010, 0b0100, 0b0100, 0b0100 },
            { 0b1111, 0b1001, 0b1001, 0b1111, 0b1001, 0b1001, 0b1111 },
            { 0b1111, 0b1001, 0b1001, 0b1111, 0b0001, 0b0001, 0b1111 },
        };

        private MeshRenderer display;
        private Texture2D digits;
        private readonly Color32[] pixels = new Color32[TextureWidth * TextureHeight];
        private long nextCheck;
        private int displayedMinute = -1;

        private void OnEnable()
        {
            display = GetComponent<MeshRenderer>();
            digits = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false)
            {
                name = "Shelf clock digits",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var properties = new MaterialPropertyBlock();
            properties.SetTexture(BaseMap, digits);
            display.SetPropertyBlock(properties);
            display.forceRenderingOff = false;
            displayedMinute = -1;
            nextCheck = 0;
            Tick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update += UpdatePreview;
#endif
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= UpdatePreview;
#endif
            if (display != null)
            {
                display.forceRenderingOff = true;
                display.SetPropertyBlock(null);
            }
            if (digits == null) return;

            if (Application.IsPlaying(gameObject)) Destroy(digits);
            else DestroyImmediate(digits);
            digits = null;
        }

        private void Update()
        {
            if (Application.IsPlaying(gameObject)) Tick();
        }

#if UNITY_EDITOR
        private void UpdatePreview()
        {
            if (!Application.IsPlaying(gameObject)) Tick();
        }
#endif

        private void Tick()
        {
            long now = Stopwatch.GetTimestamp();
            if (now < nextCheck) return;

            nextCheck = now + Stopwatch.Frequency;
            RefreshDisplay(DateTime.Now);
        }

        private void RefreshDisplay(DateTime localTime)
        {
            int minute = localTime.Hour * 60 + localTime.Minute;
            if (minute == displayedMinute) return;

            displayedMinute = minute;
            Array.Clear(pixels, 0, pixels.Length);
            DrawDigit(localTime.Hour / 10, 4);
            DrawDigit(localTime.Hour % 10, 10);
            DrawDigit(localTime.Minute / 10, 18);
            DrawDigit(localTime.Minute % 10, 24);
            pixels[2 * TextureWidth + 16] = LitPixel;
            pixels[4 * TextureWidth + 16] = LitPixel;
            digits.SetPixels32(pixels);
            digits.Apply(false);
        }

        private void DrawDigit(int digit, int left)
        {
            for (int row = 0; row < 7; row++)
            {
                int rowOffset = (6 - row) * TextureWidth + left;
                byte mask = DigitRows[digit, row];
                for (int column = 0; column < 4; column++)
                {
                    if ((mask & (0b1000 >> column)) != 0)
                        pixels[rowOffset + column] = LitPixel;
                }
            }
        }
    }
}
