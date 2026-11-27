using System;
using UnityEngine;

namespace KaramaniReborn
{
    public enum ActionState { Idle, Move, Jump, Fall, Light, Heavy, Block, Parry, Dodge, Hurt, Dead, Heal, Spirit, Shoot, Hang, Climb, Rope }
    public enum HeroIdentity { Karamani, Almos }
    public enum EnemyRole
    {
        Nefer, Spearman, Halberdier, Musketeer, Archer, Sorcerer, Captain, Arslan, KorDemir, Kurtbas, KaraMurad,
        // 2. kısım: Çatlak Kaya oymağının goblinleri (Docs/specs/2026-10-12-goblin-part2-design.md)
        Bicakci, ZehirliOkcu, Pusucu, GoblinKalkanli, Comlekci, Kaba, Kircil, Catal, KaraDis,
        // Kırçıl'ın çağırdığı yarı saydam kurt (yalnız çağrılır, bölümde doğmaz)
        RuhKurdu,
        // Çatal'ın yarı yolda bıraktığı binek: yalnız Çatal inince doğar (bölümde ve haritada doğmaz)
        Domuz
    }

    public struct InputFrame
    {
        public float move;
        public bool jump, jumpHeld, up, down, slow, light, heavy, block, dodge, heal, spirit, shoot, interact;
        public void Accumulate(InputFrame newer)
        {
            move = newer.move; jumpHeld = newer.jumpHeld; up = newer.up; down = newer.down; slow = newer.slow; block = newer.block;
            jump |= newer.jump; light |= newer.light; heavy |= newer.heavy; dodge |= newer.dodge;
            heal |= newer.heal; spirit |= newer.spirit; shoot |= newer.shoot; interact |= newer.interact;
        }
        public void ConsumeButtons() { jump = light = heavy = dodge = heal = spirit = shoot = interact = false; }
        public static InputFrame Read() => new InputFrame
        {
            move = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
            jump = Input.GetKeyDown(KeyCode.Space), jumpHeld = Input.GetKey(KeyCode.Space), up = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow),
            down = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow), slow = Input.GetKey(KeyCode.LeftControl),
            light = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J), heavy = Input.GetKeyDown(KeyCode.F), block = Input.GetMouseButton(1) || Input.GetKey(KeyCode.K),
            dodge = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift), heal = Input.GetKeyDown(KeyCode.H), spirit = Input.GetKeyDown(KeyCode.Q),
            shoot = Input.GetKeyDown(KeyCode.R), interact = Input.GetKeyDown(KeyCode.E)
        };
    }

    public sealed class Actor
    {
        public int id;
        public bool player, boss, grounded = true;
        public HeroIdentity heroIdentity;
        public bool IsAlmos => player && heroIdentity == HeroIdentity.Almos;
        // Yalnız görsel geçişler; motor konumu, can, kayıt veya saldırı gücü değildir.
        public string visualClip;
        public float visualSeconds, visualDuration, hoverLimit = .2f;
        // Pusu noktası: bölümün ZoneDefinition.perches dizisindeki sırası (-1 = bağlı değil). Davranış ayrı görevde.
        public int perch = -1;
        // Pusuda bekleyen Pusucu: gizli (hedef alınamaz), yerçekimi yok, karanlık ve silik çizilir; sıçrayınca false olur ve bir daha dönmez
        public bool perched;
        // Oda haritasında doğduğu yerin kimliği (ölümü kayda bu adla geçer); doğrusal bölümlerde ve çağrılanlarda null
        public string spawnId;
        // Tutunduğu ip (bulunulan odanın ropes dizisindeki sırası; -1 = yok)
        public int rope = -1;
        // İkili sıranın önündeki eşin arkayı beklediği süre (en çok 1.5 sn bekler, sonra yalnız ilerler)
        public float pairWait;
        // Sıçrayış oyuncuya gerçekten hasar verdi mi; vermeyen (ıskalayan ya da kaçışla atlatılan) yere çakılıp 1 sn açık kalır
        public bool pounceHit;
        // Yeniden toplanma (lider düşünce): kalan süre; ilk .6 sn duraklar, sonra 1.5 sn oyuncudan uzaklaşır
        public float regroup;
        // Yem (Sisli Koru'nun kaçan Bıçakçıları, spec §8.1): bir kez vurur, sonra silahı elinde mağara ağzına doğru öne koşar;
        // oyuncunun 7-9 birim önünde durup bekler, oyuncu 4 birime gelince yeniden koşar, ağza (x 54) varınca kaybolur.
        // Doğuşa özel bayrak (profil değil): aynı Bıçakçı profili, yalnız bu iki goblin yemdir. baitStage: 0 dövüş, 1 koşu, 2 bekleyiş
        public bool bait, baitStruck;
        public int baitStage;
        // Bölümden çıkar (yem mağaraya girdi): Simulate döngüden sonra kaldırır
        public bool despawn;
        public EnemyRole role;
        public Vector2 position, velocity;
        public float health = 100, maxHealth = 100, stamina = 100, guard = 55, maxGuard = 55;
        public int face = 1, combo = 1, potions = 3, ammo = 8;
        public ActionState state;
        public float stateTime, duration, cooldown, invincible, parryWindow, dropTimer, skillCooldown, shotCooldown, hitFlash, intentTime;
        public bool attackConnected, bufferedLight, telegraphed, pooled;
        // Prince of Persia tarzı hareket: kayarak durma süresi, tutunulan kenar, tırmanışın başladığı yer
        public float skid, grabCooldown;
        // Türün klasiklerinden: geri adım (SotN), havada ikinci zıplama ve takla, savuşturma sonrası infaz
        public bool backdash, riposting;
        public int airJumps, riposteTarget = -1;
        public float airFlip, riposte;
        public Vector2 ledge, climbFrom;
        public float jumpBuffer, coyote, staminaDelay;
        public readonly System.Collections.Generic.HashSet<int> hitTargets = new();
        public float knockback, size = 1;
        // Kalkanla itme: kalan süre ve o süredeki yatay hız (blokta da uygulanır)
        public float pushTime, pushSpeed;
        // Zehir: kalan vuruş sayısı (saniyede bir), vuruş başı hasar ve bir sonraki vuruşa kalan süre. Sendeletmez, yenilenir, üst üste binmez
        public int poisonTicks;
        public float poisonDamage, poisonTimer;
        // Hazırlıktaki sıçrayış (EnemyAttack.leap) bu saldırıda yapıldı mı
        public bool leapDone;
        // Ömürlü çağrı (Ruh Kurdu): kalan süre (0 = ömürsüz); dolunca dağılır. Hız çarpanı (ikinci evrede çağrılan kurtlar x1.3)
        public float lifeTime;
        public float speedMul = 1;
        // Hücum (Çatal): saldırının başında hesaplanan varış x'i ve koşu süresi
        public float chargeTo, chargeTime;
        // Kara Diş: üst üste yediği vuruş (saldırıya başlayınca sıfırlanır), bir saldırısı savuşturuldu mu, son hareketi ışınlanma mı,
        // çekme büyüsü kaçışla boşa çıktı mı, ardından gelecek saldırı (profildeki then yerine)
        public int hitStreak;
        public float hitStreakTime;   // son vuruştan sonra ardışıklığın kalan süresi
        public bool wasParried, blinked, pullFailed;
        public string chain;
        // Betikli yay (üçgen saldırı, kaya sekmesi): arcStart anından arcTime sn'de arcFrom'dan arcTo'ya, ortada arcBump kadar yukarı kavis;
        // süre dolunca arcTo'da asılı kalır. diveAt: dalışın ineceği yer
        public Vector2 arcFrom, arcTo, diveAt;
        public float arcStart, arcTime, arcBump;
        // Kara Diş'in ikinci evresi: üçgenin kaçıncı turu ve o turun başladığı an (hazırlıktan sonra); fırtınanın son vuruşu için kızıl
        // parıltı verildi mi; nefeslenmeden (ya da kükremeden) beri başlattığı saldırı sayısı ve kaçıncısından sonra nefesleneceği (4-5)
        public int triRound, restCount, restAfter;
        public float triBase;
        public bool lateGlint;
        public PixelCharacter view;
        // Düşman saldırısı: yürüyen saldırının tanımı, kaçıncı vuruşta olduğu, evre ve türlere özel sayaçlar
        public EnemyAttack attack;
        public int strike = -1, phase = 1;
        public float turnTimer;
        public float home;   // doğduğu x (boss arenasının merkezi)
        // İsteğe bağlı yerel karşılaşma sınırı; eski kampanyada sonsuz, davranışı değiştirmez.
        public float encounterMin = float.NegativeInfinity, encounterMax = float.PositiveInfinity;
        public bool CanEngage(float x) => x >= encounterMin && x <= encounterMax;
        public readonly System.Collections.Generic.Dictionary<string, float> attackReady = new();
        public float Progress => duration > 0 ? Mathf.Clamp01(stateTime / duration) : 0;
        public bool Dead => health <= 0 || state == ActionState.Dead;
        public bool Attacking => state is ActionState.Light or ActionState.Heavy or ActionState.Spirit;
        public bool Locked => state is ActionState.Light or ActionState.Heavy or ActionState.Dodge or ActionState.Hurt or ActionState.Heal or ActionState.Spirit or ActionState.Shoot or ActionState.Dead or ActionState.Hang or ActionState.Climb or ActionState.Rope;
        public void Enter(ActionState next, float seconds = 0) { state = next; stateTime = 0; duration = seconds; attackConnected = false; leapDone = false; pounceHit = false; telegraphed = false; backdash = false; riposting = false; hitTargets.Clear(); attack = null; strike = -1; arcTime = 0; chain = null; pullFailed = false; triRound = 0; triBase = 0; lateGlint = false; }
    }

    public struct Surface
    {
        public float left, right, y, thickness;
        public bool oneWay, wood;
        // Ufalanan kaya çıkıntısı (tek yönlü): üstüne basılınca .6 sn titrer ve düşer; bir daha yerine gelmez (odalarda)
        public bool crumble;
        // İşaretli çift zıplama noktası: altındaki yüzeyden 3.2'ye kadar yüksekte olabilir (yoksa en çok 1.8; RoomMap.Validate)
        public bool doubleJump;
        // Kalıcı kimlik (ufalanan kaya): düşmüş olması "oda#key" adıyla kayda geçer; boşsa sıra kullanılır
        public string key;
        public Surface(float l, float r, float height, float thick = .6f, bool platform = false, bool wooden = false)
        { left = l; right = r; y = height; thickness = thick; oneWay = platform; wood = wooden; crumble = false; doubleJump = false; key = null; }
    }

    public sealed class ZoneDefinition
    {
        public const int Count = 7;
        public int index;
        public string title, subtitle, objective, bossName;
        // Bölüme girişte bir kez gösterilen kısım başlığı (boşsa yok)
        public string banner = "";
        public Color ambient, fog, accent;
        public bool snow;
        public float length = 57, floor = -2.25f;
        // Varsayılanlar mevcut bölümlerin kadrajını korur; ayrı çevre parkuru daha uzun olabilir.
        public float cameraMinX = -7.5f, cameraMaxX = 60.5f;
        public Surface[] surfaces;
        // Pusu noktaları (dünya konumu): zeminden 2.2-3.2 yukarıda, yürünebilir zeminin üstünde, boşluğun üstünde değil
        public Vector2[] perches = Array.Empty<Vector2>();
        // Oda haritası (SotN tarzı, Rooms.cs): null ise bölüm doğrusaldır (0-5; 6 mağara haritasıdır). Odalı bölümde surfaces, perches, walls ve floor
        // bulunulan odanınkilerdir; oda değişince GameWorld bunları yeniden kurar
        public RoomMap rooms;
        // Katı duvarlar (yan duvar, tavan, kapalı geçit); eski doğrusal bölümlerde boş, oda ve çevre denemelerinde etkin.
        public Rect[] walls = Array.Empty<Rect>();

        // 2. kısım beş bölümdür (spec §8): 4 Yağma Yolu (açık alan, dalgalar), 5 Sisli Koru (mağaraya kovalama),
        // 6 Çatlak Kaya Mağaraları (tek oda haritası, üç bölge = bölüm 7-9; Resources/Maps/cave.json).
        // Bölge sanatı gelene kadar mevcut arka plan resimleri ödünç alınır: 4 -> 1 (yanmış kül), 5 -> 2 (sisli orman),
        // 6 -> 3 (koyulaştırılmış). Resimlere dokunulmaz.
        public static int ArtIndexFor(int index) => index switch { 4 => 1, 5 => 2, 6 => 3, _ => index };
        public int artIndex => ArtIndexFor(index);
        // Işık, sis ve renk görünüşü: 4 sıcak kül (eski 6), 5 yeşil sis (eski 4), 6 soğuk mağara (eski 5)
        public static int LookFor(int index) => index switch { 4 => 6, 5 => 4, 6 => 5, _ => index };

        public static ZoneDefinition Create(int index, RoomMap roomMap = null)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index), "Bölge 0-6 arasında olmalı");
            string[] names = { "KIZIL SURLAR", "YANMIŞ MAHALLE", "KURT GEÇİDİ", "KARANLIK KALE", "YAĞMA YOLU", "SİSLİ KORU", "ÇATLAK KAYA MAĞARALARI" };
            string[] sub = { "Gün batımında sınır", "Küllerin arasındaki iz", "Ayın altında uyananlar", "Son nöbet", "Sınırda kervan yolu", "Mağaraya kovalama", "Oymağın inleri" };
            string[] bosses = { "Bayraktar Arslan", "Humbaracıbaşı Kör Demir", "Deli Kurtbaş", "Yeniçeri Ağası Kara Murad", "", "", "Oymak Beyi Kara Diş" };
            string[] objectives = { "", "", "", "", "Dalgaları püskürt. Yolu aç.", "Kaçanları izle. Mağara ağzına ulaş.", "Mağarada ilerle. Oymak Beyi'ni bul." };
            int look = LookFor(index);
            return new ZoneDefinition {
                index = index, title = names[index], subtitle = sub[index], bossName = bosses[index], objective = index >= 4 ? objectives[index] : "İç kapıya ulaş. Nöbeti kır.",
                banner = index == 4 ? "İkinci Kısım · Çatlak Kaya".ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) : "",
                // görünüş 4: yeşil-gri sis, 5: soğuk koyu mavi-gri mağara, 6: sıcak külle koyu sarı
                ambient = look switch { 0 => new Color(1, .92f, .83f), 3 => new Color(.85f, .93f, 1), 4 => new Color(.80f, .90f, .84f), 5 => new Color(.66f, .74f, .88f), 6 => new Color(1, .86f, .62f), _ => new Color(.84f, .88f, 1) },
                fog = look switch { 0 => new Color(.21f, .23f, .28f), 4 => new Color(.19f, .27f, .24f), 5 => new Color(.11f, .15f, .22f), 6 => new Color(.26f, .19f, .11f), _ => new Color(.23f, .29f, .38f) },
                accent = look switch { 0 => new Color(1, .65f, .27f), 4 => new Color(.58f, .78f, .56f), 5 => new Color(.50f, .68f, .86f), 6 => new Color(.95f, .68f, .26f), _ => new Color(.88f, .73f, .45f) },
                snow = index == 3,
                surfaces = SurfacesFor(index), perches = PerchesFor(index),
                // Mağara: oda haritası veri dosyasından (harita yalnız orada tanımlıdır)
                rooms = index == 6 ? roomMap ?? RoomMapData.Cave() : null
            };
        }

        // 2. kısmın doğrusal bölümleri: zemin bandı (uzunluk 57, zemin -2.25) 1. kısımla aynı; boşluklar 2.8'den geniş değil
        static Surface[] SurfacesFor(int index)
        {
            switch (index)
            {
                case 4:   // Yağma Yolu: düz, geniş sınır yolu; iki yanmış kervan arabası (ahşap, üstüne çıkılır)
                    return new[] {
                        new Surface(-8, 61, -2.25f, 3.4f),
                        new Surface(15, 18.5f, -.85f, .5f, true, true), new Surface(36, 39.5f, -.85f, .5f, true, true)
                    };
                case 5:   // Sisli Koru: devrik kütük ve dal platformları, üç zemin parçası; sonunda mağara ağzı (x 54)
                    return new[] {
                        new Surface(-8, 11.8f, -2.25f, 3.4f), new Surface(14.4f, 27.5f, -2.25f, 3.4f), new Surface(30, 61, -2.25f, 3.4f),
                        new Surface(6.5f, 9.8f, -.85f, .5f, true, true), new Surface(16.5f, 20.2f, -.8f, .5f, true, true),
                        new Surface(22.4f, 25.8f, -.45f, .5f, true, true), new Surface(33.6f, 37.2f, -.8f, .5f, true, true),
                        new Surface(41.5f, 45.5f, -.5f, .5f, true, true), new Surface(47.8f, 51, -.85f, .5f, true, true)
                    };
                default:
                    return new[] {
                        new Surface(-8, 13.5f, -2.25f, 3.4f), new Surface(15.7f, 29.5f, -2.25f, 3.4f), new Surface(31.5f, 61, -2.25f, 3.4f),
                        new Surface(7, 10.6f, -.9f, .5f, true, true), new Surface(12.4f, 17.1f, -.8f, .55f, true, true),
                        new Surface(23.5f, 26.6f, -.75f, .5f, true), new Surface(28.2f, 33, -.45f, .5f, true, true),
                        new Surface(37.4f, 40.7f, -.85f, .5f, true), new Surface(43, 47.5f, -.75f, .5f, true, true)
                    };
            }
        }

        // Pusu noktaları (Docs/specs/2026-10-12-goblin-part2-design.md §2.3): zeminden 2.2-3.2 yukarıda. Sisli Koru'nun üç dalı;
        // mağaranın pusu noktaları odalardadır (cave.json), açık alanda pusu yok
        static Vector2[] PerchesFor(int index) => index switch
        {
            5 => new[] { new Vector2(10.9f, .55f), new Vector2(31.6f, .75f), new Vector2(53, .5f) },   // dal, devrik kütük üstü, ağaç
            _ => Array.Empty<Vector2>(),
        };
    }

    public static class KinematicMotor
    {
        public static void Step(Actor actor, ZoneDefinition zone, float dt, bool cutJump = false)
        {
            Vector2 old = actor.position;
            if (!actor.grounded) actor.velocity.y -= (cutJump && actor.velocity.y > 0 ? 31 : 20) * dt;
            actor.position += actor.velocity * dt;
            if (zone.rooms == null) actor.position.x = Mathf.Clamp(actor.position.x, -5, zone.length + 1.6f);
            // Açık alana bağlı evlerde de gerçek duvar/tavan vardır. Boş duvar dizili eski yollar değişmez.
            if (zone.walls.Length > 0) Solid(actor, zone, old);
            bool standing = false; float top = float.NegativeInfinity;
            foreach (var s in zone.surfaces)
            {
                if (s.oneWay && actor.dropTimer > 0) continue;
                if (actor.position.x < s.left - .08f || actor.position.x > s.right + .08f) continue;
                if (actor.velocity.y <= 0 && old.y >= s.y - .055f && actor.position.y <= s.y + .04f && s.y > top) { top = s.y; standing = true; }
            }
            actor.grounded = standing;
            if (standing) { actor.position.y = top; actor.velocity.y = 0; }
        }

        // Gövde: yarı genişlik ve boy (duvar ve tavan çarpışması için)
        public const float BodyHalf = .25f;
        public static float BodyHeight(Actor a) => 1.75f * Mathf.Max(.6f, a.size);

        // Odadaki katı duvarlar: önce yatay (eski yükseklikte gövde duvara girdiyse geldiği yana itilir), sonra tavan
        // (yükselirken baş duvarın altına çarpar). Duvarın üstünde durmak yüzeylerle olur (Rooms.cs duvar üstüne yüzey koyar)
        static void Solid(Actor actor, ZoneDefinition zone, Vector2 old)
        {
            float half = BodyHalf, height = BodyHeight(actor);
            foreach (var r in zone.walls)
            {
                if (old.y + height <= r.yMin || old.y >= r.yMax - .01f) continue;
                if (actor.position.x + half <= r.xMin || actor.position.x - half >= r.xMax) continue;
                actor.position.x = old.x <= r.center.x ? r.xMin - half : r.xMax + half;
                actor.velocity.x = 0;
            }
            foreach (var r in zone.walls)
            {
                if (actor.position.x + half <= r.xMin || actor.position.x - half >= r.xMax) continue;
                if (actor.velocity.y > 0 && old.y + height <= r.yMin + .02f && actor.position.y + height > r.yMin)
                { actor.position.y = r.yMin - height; actor.velocity.y = 0; }
            }
        }
    }
}
