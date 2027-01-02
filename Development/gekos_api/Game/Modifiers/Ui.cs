using UnityEngine;
using UnityEngine.UI;

namespace gekos_api.Game.Modifiers
{
    //What everything that this mod draws has in common
    static class Ui
    {
        public static readonly Color GREEN = new Color(.52f, 1f, .62f);

        //As big as its parent, or bigger by some amount
        public static void Stretch(this RectTransform rect, float past = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-past, -past);
            rect.offsetMax = new Vector2(past, past);
        }

        //A plain rectangle that can't be clicked
        public static Image Block(Transform parent, string name, Color color)
        {
            var image = new GameObject(name).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static T GetOrAdd<T>(this GameObject target) where T : Component
        {
            var existing = target.GetComponent<T>();
            return existing != null ? existing : target.AddComponent<T>();
        }

        public static void SetAlpha(this GameObject target, float alpha) => target.GetOrAdd<CanvasGroup>().alpha = alpha;

        //Keeps it where it is when the game arranges everything around it
        public static void IgnoreLayout(this GameObject target) => target.GetOrAdd<LayoutElement>().ignoreLayout = true;
    }
}
