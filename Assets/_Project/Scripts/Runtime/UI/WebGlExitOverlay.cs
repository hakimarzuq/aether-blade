using System;
using UnityEngine;
using UnityEngine.UI;

namespace AetherBlade.UI
{
    /// <summary>
    /// Displays a sleek, Hollow Knight-styled farewell veil when the player clicks QUIT GAME in WebGL,
    /// since browsers block <see cref="Application.Quit"/> from closing tabs.
    /// Exits fullscreen cleanly and offers a RETURN TO MENU button so the player is never trapped.
    /// </summary>
    public static class WebGlExitOverlay
    {
        private const string OverlayRootName = "WebGL_ExitOverlayCanvas";

        public static void Show(Font preferredFont = null, Action onReturnToMenu = null)
        {
            Screen.fullScreen = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            GameObject existing = GameObject.Find(OverlayRootName);
            if (existing != null)
            {
                existing.SetActive(true);
                return;
            }

            Font uiFont = preferredFont != null
                ? preferredFont
                : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject(OverlayRootName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.matchWidthOrHeight = 0.5f;

            // Fullscreen obsidian veil
            var backdrop = CreateRect("Backdrop", canvasGo.transform);
            StretchFull(backdrop);
            var bgImg = backdrop.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0.02f, 0.024f, 0.035f, 0.96f);

            // Center column container
            var column = CreateRect("Content", backdrop);
            column.anchorMin = new Vector2(0.5f, 0.5f);
            column.anchorMax = new Vector2(0.5f, 0.5f);
            column.pivot = new Vector2(0.5f, 0.5f);
            column.sizeDelta = new Vector2(920.0f, 440.0f);

            CreateLabel(column, "Title", "AETHERBLADE", uiFont, 58, new Color(0.95f, 0.96f, 1.0f, 1.0f), new Vector2(0.0f, 115.0f), new Vector2(880.0f, 80.0f));
            CreateDivider(column, new Vector2(0.0f, 55.0f), 340.0f);
            CreateLabel(column, "Subtitle", "THANK YOU FOR PLAYING", uiFont, 28, new Color(0.84f, 0.87f, 0.94f, 0.95f), new Vector2(0.0f, 2.0f), new Vector2(860.0f, 48.0f));
            CreateLabel(column, "Hint", "You may now safely close this browser tab.", uiFont, 20, new Color(0.62f, 0.67f, 0.76f, 0.85f), new Vector2(0.0f, -46.0f), new Vector2(860.0f, 40.0f));

            // Return to Menu button so players are never stuck if they clicked Quit accidentally
            var btnRect = CreateRect("ReturnToMenuButton", column);
            btnRect.anchorMin = new Vector2(0.5f, 0.5f);
            btnRect.anchorMax = new Vector2(0.5f, 0.5f);
            btnRect.pivot = new Vector2(0.5f, 0.5f);
            btnRect.anchoredPosition = new Vector2(0.0f, -135.0f);
            btnRect.sizeDelta = new Vector2(320.0f, 56.0f);

            var btnBg = btnRect.gameObject.AddComponent<Image>();
            btnBg.color = new Color(0.11f, 0.13f, 0.18f, 0.85f);

            var btn = btnRect.gameObject.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = new Color(1.0f, 1.0f, 1.0f, 0.85f);
            colors.highlightedColor = new Color(1.0f, 1.0f, 1.0f, 1.0f);
            colors.pressedColor = new Color(0.75f, 0.82f, 0.95f, 1.0f);
            btn.colors = colors;

            var btnLabel = CreateLabel(btnRect, "Label", "RETURN TO MENU", uiFont, 22, new Color(0.92f, 0.95f, 1.0f, 1.0f), Vector2.zero, new Vector2(300.0f, 48.0f));
            btnLabel.raycastTarget = false;

            btn.onClick.AddListener(() =>
            {
                UnityEngine.Object.Destroy(canvasGo);
                onReturnToMenu?.Invoke();
            });
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Text CreateLabel(
            Transform parent,
            string name,
            string text,
            Font font,
            int fontSize,
            Color color,
            Vector2 anchoredPos,
            Vector2 size)
        {
            var rect = CreateRect(name, parent);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var label = rect.gameObject.AddComponent<Text>();
            label.text = text;
            label.font = font;
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        private static void CreateDivider(Transform parent, Vector2 anchoredPos, float width)
        {
            var rect = CreateRect("Divider", parent);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(width, 2.0f);

            var img = rect.gameObject.AddComponent<Image>();
            img.color = new Color(0.82f, 0.87f, 0.96f, 0.45f);
        }
    }
}
