using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace KaramaniReborn
{
    // Kaynaklar tek sayfa olarak, pozlar ise aynı oyun çizicisiyle gösterilir.
    // Katalog sırasında simülasyon durur; sayfa seçimi hiçbir yeteneği etkinleştirmez.
    public sealed class AlmosArtGallery : IDisposable
    {
#pragma warning disable CS0649
        [Serializable] public sealed class Source { public string id, file, title, status, sha256; public int width, height; }
        [Serializable] sealed class Catalog { public Source[] sheets; }
#pragma warning restore CS0649
        readonly GameRoot game;
        readonly GameObject panel, captionRoot;
        readonly RawImage image;
        readonly AspectRatioFitter fitter;
        readonly Text caption;
        readonly Catalog catalog;
        Texture2D texture;
        int mode, page, clip;
        float time;
        public bool Active => mode != 0;
        public int SourceCount => catalog.sheets.Length;
        public Source CurrentSource => catalog.sheets[page];
        public Source SourceAt(int index) => catalog.sheets[index];
        public static readonly string[] Clips = { "hover", "idle", "combat_idle", "stop", "jump_start", "air_a", "air_b", "land", "hard_land", "dodge", "guard", "backstep", "parry", "guard_hit", "light1", "light2", "light3", "air_attack", "hurt", "knockdown", "getup", "inspect", "dead", "interact", "crouch", "crouch_move" };
        static readonly string[] Titles = { "Süzülme", "Bekleme", "Dövüş beklemesi", "Duruş", "Sıçrama hazırlığı", "Hava hareketi A", "Yukarı uzanma", "İniş", "Sert iniş", "Kaçış", "Savunma", "Geri adım", "Savuşturma", "Savunmada darbe", "Hafif darbe 1", "Hafif darbe 2", "Hafif darbe 3", "Hava saldırısı", "Hasar", "Yere savrulma", "Yerden kalkma", "İnceleme", "Ölüm", "Etkileşim", "Çömelme", "Alçak ilerleme" };

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero; return rt;
        }

        public AlmosArtGallery(GameRoot game)
        {
            this.game = game;
            string path = Path.Combine(Application.streamingAssetsPath, "AlmosArt", "catalog.json");
            catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(path));
            if (catalog?.sheets == null || catalog.sheets.Length != 43) throw new InvalidDataException("Álmos çizim kataloğu eksik");
            var rect = Rect("Álmos çizim kataloğu", game.hud.root, Vector2.zero, Vector2.one); panel = rect.gameObject;
            rect.gameObject.AddComponent<Image>().color = new Color(.035f, .035f, .045f, .98f);
            var area = Rect("Kaynak görünümü", rect, new Vector2(.05f, .12f), new Vector2(.95f, .86f));
            var photo = Rect("Özgün Meshy sayfası", area, Vector2.zero, Vector2.one);
            image = photo.gameObject.AddComponent<RawImage>(); image.raycastTarget = false;
            fitter = photo.gameObject.AddComponent<AspectRatioFitter>(); fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var title = Rect("Katalog açıklaması", game.hud.root, new Vector2(.04f, .87f), new Vector2(.96f, .99f));
            captionRoot = title.gameObject; captionRoot.AddComponent<Image>().color = new Color(.025f,.025f,.035f,.97f);
            caption = Rect("Sayfa adı", title, new Vector2(.02f,.05f), new Vector2(.98f,.95f)).gameObject.AddComponent<Text>();
            caption.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); caption.fontSize = 27;
            caption.alignment = TextAnchor.MiddleCenter; caption.color = Color.white; caption.raycastTarget = false;
            panel.SetActive(false); captionRoot.SetActive(false);
        }

        public void HandleInput()
        {
            if (Input.GetKeyDown(KeyCode.F3)) { if (mode == 1) Close(); else ShowSource(page); }
            if (Input.GetKeyDown(KeyCode.F4)) { if (mode == 2) Close(); else ShowClip(clip); }
            if (!Active) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            int direction = Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.RightArrow) ? 1 : Input.GetKeyDown(KeyCode.PageUp) || Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
            if (direction != 0) { if (mode == 1) ShowSource(page + direction); else ShowClip(clip + direction); }
        }

        public void ShowSource(int index)
        {
            page = (index % SourceCount + SourceCount) % SourceCount; mode = 1;
            game.world.player.view.PreviewClip = null;
            ReleaseTexture();
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            if (!texture.LoadImage(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, "AlmosArt", CurrentSource.file)), true))
                throw new InvalidDataException("Álmos sayfası okunamadı: " + CurrentSource.id);
            image.texture = texture; fitter.aspectRatio = texture.width / (float)texture.height;
            caption.text = (page + 1) + "/" + SourceCount + " · " + CurrentSource.id.ToUpperInvariant() + " · " + CurrentSource.title + "\n" + CurrentSource.status + " · ←/→ sayfa · F3 / Esc kapat";
            panel.SetActive(true); captionRoot.SetActive(true);
        }

        public void ShowClip(int index)
        {
            clip = (index % Clips.Length + Clips.Length) % Clips.Length; mode = 2; time = 0;
            ReleaseTexture(); panel.SetActive(false); captionRoot.SetActive(true);
            caption.text = "ÁLMOS · " + Titles[clip] + " · " + (clip + 1) + "/" + Clips.Length + "\n←/→ poz dizisi · F4 / Esc oyuna dön";
            game.world.player.view.PreviewClip = Clips[clip];
        }

        public void Tick(float dt, float clock)
        {
            if (mode != 2) return;
            time += dt; var view = game.world.player.view;
            view.PreviewProgress = Mathf.Repeat(time / 1.6f, 1); view.Render(game.world.player, dt, clock);
        }

        public void Close()
        {
            mode = 0; panel.SetActive(false); captionRoot.SetActive(false); ReleaseTexture();
            game.world.player.view.PreviewClip = null; game.world.player.view.ResetContacts();
            game.world.player.view.Render(game.world.player, 0, game.world.clock);
        }
        void ReleaseTexture()
        {
            image.texture = null;
            if (texture) { if (Application.isPlaying) UnityEngine.Object.Destroy(texture); else UnityEngine.Object.DestroyImmediate(texture); texture = null; }
        }
        public void Dispose()
        {
            if (game && game.world?.player?.view != null) game.world.player.view.PreviewClip = null;
            ReleaseTexture();
            if (Application.isPlaying) { UnityEngine.Object.Destroy(panel); UnityEngine.Object.Destroy(captionRoot); }
            else { UnityEngine.Object.DestroyImmediate(panel); UnityEngine.Object.DestroyImmediate(captionRoot); }
        }
    }
}
