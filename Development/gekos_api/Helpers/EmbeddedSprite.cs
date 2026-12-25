using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace gekos_api.Helpers
{
    //Images that are part of the DLL, see gekos_api.csproj
    static class EmbeddedSprite
    {
        private static readonly Dictionary<string, Sprite> loaded = new Dictionary<string, Sprite>();

        public static Sprite Load(string name)
        {
            if (loaded.TryGetValue(name, out Sprite known) && known != null) return known;

            using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new Exception($"There's no image called {name}");
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            if (!ImageConversion.LoadImage(texture, (Il2CppStructArray<byte>)bytes)) throw new Exception($"{name} isn't a valid image");
            texture.KeepLoaded();

            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
            sprite.KeepLoaded();
            return loaded[name] = sprite;
        }
    }
}
