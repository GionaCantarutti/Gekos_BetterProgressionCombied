using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace gekos_api.Game.Modifiers
{
    //A glowing outline that slowly breathes
    static class Glow
    {
        private const string OBJECT_NAME = "Gekos Glow";
        private const int REACH = 10; //How far it goes past the edge
        private const int SIZE = 40;
        private const float SECONDS = 3.2f;

        private static readonly Color COLOR = new Color(.52f, 1f, .62f);
        private static readonly List<Image> glowing = new List<Image>();
        private static Sprite sprite;

        public static void AddTo(Transform target)
        {
            var image = new GameObject(OBJECT_NAME).AddComponent<Image>();
            image.transform.SetParent(target, false);
            image.sprite = Outline();
            image.type = Image.Type.Sliced;
            image.color = COLOR;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = new Vector2(-REACH, -REACH);
            image.rectTransform.offsetMax = new Vector2(REACH, REACH);
            glowing.Add(image);
        }

        //Every frame
        public static void Breathe()
        {
            if (glowing.Count == 0) return;
            float strength = .5f - .5f * Mathf.Cos(Time.unscaledTime * 2 * Mathf.PI / SECONDS);
            var color = new Color(COLOR.r, COLOR.g, COLOR.b, Mathf.Lerp(.15f, 1, strength));
            for (int i = glowing.Count - 1; i >= 0; i--)
            {
                if (glowing[i] == null) glowing.RemoveAt(i);
                else if (glowing[i].isActiveAndEnabled) glowing[i].color = color;
            }
        }

        private static Sprite Outline()
        {
            if (sprite != null) return sprite;

            var texture = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int x = 0; x < SIZE; x++)
            {
                for (int y = 0; y < SIZE; y++) texture.SetPixel(x, y, new Color(1, 1, 1, Strength(x + .5f, y + .5f)));
            }
            texture.Apply();

            const float border = REACH + 4;
            sprite = Sprite.Create(texture, new Rect(0, 0, SIZE, SIZE), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        //A thin line around the edge that fades towards the outside, and nothing within it
        private static float Strength(float x, float y)
        {
            float outX = Mathf.Max(REACH - x, x - (SIZE - REACH));
            float outY = Mathf.Max(REACH - y, y - (SIZE - REACH));
            if (outX <= 0 && outY <= 0) return Mathf.Max(outX, outY) > -1.5f ? 1 : 0;

            float distance = Mathf.Sqrt(Mathf.Pow(Mathf.Max(outX, 0), 2) + Mathf.Pow(Mathf.Max(outY, 0), 2));
            return .75f * Mathf.Pow(Mathf.Max(0, 1 - distance / REACH), 2);
        }
    }
}
