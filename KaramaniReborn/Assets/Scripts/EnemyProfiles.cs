using System.Collections.Generic;

namespace KaramaniReborn
{
    public enum AttackKind { Melee, Slam, Bullet, Arrow, Volley, FlameWave, Orbs, Reload, Backstep, Teleport, Summon, Rage, Grenade, ArenaFire, Pull, LeapOver, LeapSlam, Pounce, Curse, Heal, Charge, Dismount, Blink, Triangle, RockLeap, SkyFire, Rest }

    // Bir düşman saldırısı. Süreler saniye, mesafeler dünya birimi; oyun dengesi yalnız buradan ayarlanır.
    // Kırmızı (red) saldırı blok ve savuşturmayla durmaz: yalnız kaçışın dokunulmazlığı ya da zıplama kurtarır.
    public sealed class EnemyAttack
    {
        public string name, clip;
        public AttackKind kind = AttackKind.Melee;
        public float windup, active, recovery, minRange, reach, damage, dash, push, cooldown = .8f, hitGap;
        // Kalkanla itme: blok ya da savuşturma da olsa oyuncuyu pushBack birim geri iter, dayanıklılığından staminaDrain düşer
        public float pushBack, staminaDrain;
        // Boss alanları: yalnız bu evrede (0 = iki evre); yakalama (oyuncu saldırmıyor ve dokunulmaz değilken);
        // eşit aralık yerine vuruş anları; çağrı (tür, sayı); arkasında bıraktığı ateş (genişlik, süre, vuruş başı hasar);
        // sıçrayıp çakılmanın etki yarıçapı
        public int phase;
        public bool grab;
        public float[] hitTimes;
        public EnemyRole summon; public int summonCount;
        public float patchWidth, patchLife, patchDamage = 6, radius;
        // Vuruş mesafesi: seçim mesafesinden (reach) farklıysa (uzaktan başlayan hücum yalnız temas edince vurur)
        public float hitReach;
        // Zehir (ok isabet edince): saniyede poisonDamage hasar, poisonSeconds saniye; yenilenir, üst üste binmez
        public float poisonDamage, poisonSeconds;
        // Hazırlığın son leapTime saniyesinde oyuncuya doğru leap birim sıçrar (iner inmez vurur); en çok oyuncunun 1 birim önüne kadar
        public float leap, leapTime;
        // Üstünden aşan sıçrayışta oyuncunun arkasında (ya da önünde) duracağı uzaklık
        public float landGap = 1.6f;
        // Blok tutan oyuncunun kaybettiği dayanıklılık (0 = genel kural: ağır 65, diğeri hasar x 1.3)
        public float blockDrain;
        public int hits = 1;
        public bool red, heavy, punish, first;
        // Işınlanma uzağa mı (kemik sisi: oyuncunun arkasına değil, ondan uzağa); yalnız köşeye sıkışınca seçilir (itme dalgası)
        public bool far, cornered;
        public string then;   // bitince hemen başlayan saldırı (tüfekte doldurma)
        // Kara Diş: savuşturulunca sendeleme (0 = profilinki); yalnız son vuruşu savuşturulursa sendeler (öncekiler yalnız sekilir);
        // yalnız oyuncu üstündeyken seçilen yukarı kesik; vuruşsuz büyü (çekme); oyuncunun içinden geçen atılışın boyu (0 = Çatal'ın hücumu);
        // ikinci vuruşun hasarı (üçgen saldırının çakılması)
        public float parryStagger;
        public bool lastParry, above, spell;
        public float dashThrough, damage2;
        // Kara Diş'in ikinci evresi: son vuruş kırmızı ve damage2 hasarlı (pala fırtınası); ikinci evrede top sayısı (0 = hits);
        // ikinci evredeki bekleme (0 = genel kural: bekleme x .6)
        public bool lastRed;
        public int phase2Hits;
        public float phase2Cooldown;
        public float Duration => windup + active + recovery;
        public bool Ranged => kind is AttackKind.Bullet or AttackKind.Arrow or AttackKind.Volley or AttackKind.FlameWave or AttackKind.Orbs or AttackKind.Curse or AttackKind.Heal;
    }

    // Düşman türü: değerler, tuttuğu mesafe ve saldırı listesi (Docs/specs/2026-10-12-enemy-roster-design.md §3)
    public sealed class EnemyProfile
    {
        public string title, sheet;
        public float health, guard, speed, keepMin, keepMax, size = .98f, phaseAt, turnDelay;
        public bool halfBoss, shielded, ranged;
        // Çatlak Kaya oymağının goblini: saldırı sırası insanlardan ayrı sayılır (en çok 3)
        public bool goblin;
        // Duruş: kendi saldırısını yürütürken vurulunca durmaz (can ve denge yine düşer); yalnız denge kırılınca sendeler
        public bool poise;
        // Duruş her an geçerli: hafif ve ağır vuruş saldırı dışında da sendeletmez, yalnız denge kırılınca sendeler
        public bool poiseAlways;
        // İkili sıra: yakınındaki aynı türden eşiyle (<= 3 birim) ön ve arka olarak yürür; arka olan pairGap birim gerisinde durur (0 = yok)
        public float pairGap;
        // Oyuncunun ağır vuruşunda yere serilme süresi (0 = yok): sıradan goblinler
        public float heavyKnockdown;
        // Savuşturulunca sendeleme süresi (denge kırılınca her zaman .9 sn)
        public float parryStagger = .9f;
        // Evre geçişi: canı phaseAt'e inince oynayan saldırı (dokunulmaz); ikinci evrede hız ve alınan hasar çarpanı,
        // sendelemezlik (çılgınlık)
        public string phaseShift;
        public float phase2Speed = 1, phase2Taken = 1;
        public bool phase2Unstoppable;
        public float bulk;   // vurulma kutusu genişlik çarpanı (0 = size)
        // Çatal: ikinci evrede duruşu kalmaz, boyu küçülür (binekten indi); uyanma menzili (0 = olağan: boss'ta 10)
        public bool phase2NoPoise;
        public float phase2Size, wakeRange;
        public EnemyAttack[] attacks;

        public EnemyAttack Find(string name) { foreach (var a in attacks) if (a.name == name) return a; return null; }
        public static EnemyProfile For(EnemyRole role) => Table[role];

        static EnemyProfile() { foreach (var p in Table.Values) foreach (var a in p.attacks) a.clip ??= a.name; }

        static readonly Dictionary<EnemyRole, EnemyProfile> Table = new()
        {
            [EnemyRole.Nefer] = new EnemyProfile
            {
                title = "Kılıç Neferi", sheet = "duelist", health = 70, guard = 35, speed = 1.35f, keepMin = .9f, keepMax = 1.5f,
                attacks = new[]
                {
                    // İkinci vuruş oyuncunun .4 sn'lik dokunulmazlığından sonra iner
                    new EnemyAttack { name = "combo", windup = .35f, active = .6f, hitGap = .45f, hits = 2, recovery = .35f, reach = 1.5f, damage = 14, punish = true },
                    new EnemyAttack { name = "lunge", windup = .3f, active = .2f, recovery = .4f, minRange = 1.8f, reach = 2.6f, dash = 1.2f, damage = 16, cooldown = 2.5f },
                }
            },
            [EnemyRole.Spearman] = new EnemyProfile
            {
                title = "Kalkanlı Mızrakçı", sheet = "shield", health = 95, guard = 75, speed = 1.1f, keepMin = 1.4f, keepMax = 2.2f,
                shielded = true, turnDelay = .6f, poise = true,
                attacks = new[]
                {
                    new EnemyAttack { name = "thrust", windup = .4f, active = .15f, recovery = .45f, reach = 2.4f, damage = 16 },
                    new EnemyAttack { name = "bash", windup = .25f, active = .12f, recovery = .4f, reach = 1.2f, damage = 8, pushBack = 1.5f, staminaDrain = 20, punish = true, cooldown = 1.5f },
                }
            },
            [EnemyRole.Halberdier] = new EnemyProfile
            {
                title = "Teberli", sheet = "duelist", health = 110, guard = 90, speed = 1f, keepMin = 1.8f, keepMax = 2.6f, poise = true,
                attacks = new[]
                {
                    new EnemyAttack { name = "shove", windup = .2f, active = .12f, recovery = .8f, reach = 1f, damage = 6, push = 6, punish = true, first = true, cooldown = 2 },
                    new EnemyAttack { name = "chop", windup = .55f, active = .15f, recovery = .8f, reach = 2.4f, damage = 20, heavy = true },
                    new EnemyAttack { name = "sweep", windup = .6f, active = .2f, recovery = .8f, reach = 2.8f, damage = 22, red = true, cooldown = 1.6f },
                }
            },
            [EnemyRole.Musketeer] = new EnemyProfile
            {
                title = "Tüfekli", sheet = "archer", health = 55, guard = 30, speed = 1.2f, keepMin = 5, keepMax = 9, ranged = true,
                attacks = new[]
                {
                    new EnemyAttack { name = "butt", windup = .25f, active = .12f, recovery = .4f, reach = 1.3f, damage = 12, push = 4, punish = true },
                    new EnemyAttack { name = "aim", kind = AttackKind.Bullet, windup = 1.2f, active = .05f, recovery = .3f, minRange = 2, reach = 12, damage = 35, red = true, then = "reload", cooldown = 0 },
                    new EnemyAttack { name = "reload", kind = AttackKind.Reload, active = 2 },
                }
            },
            [EnemyRole.Archer] = new EnemyProfile
            {
                title = "Okçu", sheet = "archer", health = 50, guard = 25, speed = 1.3f, keepMin = 6, keepMax = 10, ranged = true,
                attacks = new[]
                {
                    new EnemyAttack { name = "backstep", kind = AttackKind.Backstep, active = .3f, recovery = .1f, reach = 2.5f, dash = -2, first = true, cooldown = 2 },
                    new EnemyAttack { name = "dagger", windup = .25f, active = .12f, recovery = .35f, reach = 1.2f, damage = 9 },
                    new EnemyAttack { name = "arrow", clip = "shoot", kind = AttackKind.Arrow, windup = .45f, active = .05f, recovery = .4f, minRange = 2, reach = 11, damage = 14, cooldown = 1.2f },
                    new EnemyAttack { name = "volley", kind = AttackKind.Volley, windup = .6f, active = .05f, recovery = .5f, minRange = 4, reach = 11, damage = 18, red = true, cooldown = 3 },
                }
            },
            [EnemyRole.Sorcerer] = new EnemyProfile
            {
                title = "Paşanın Büyücüsü", sheet = "captain", health = 220, guard = 60, speed = 1f, keepMin = 4, keepMax = 8, size = 1,
                halfBoss = true, ranged = true, phaseAt = .5f, poise = true, parryStagger = 1.4f,
                attacks = new[]
                {
                    new EnemyAttack { name = "teleport", kind = AttackKind.Teleport, windup = .35f, active = .05f, recovery = .35f, reach = 1.8f, first = true, cooldown = 4 },
                    new EnemyAttack { name = "staff", windup = .3f, active = .6f, hitGap = .45f, hits = 2, recovery = .4f, reach = 1.6f, damage = 15, punish = true },
                    new EnemyAttack { name = "slam", kind = AttackKind.Slam, windup = .5f, active = .12f, recovery = .6f, reach = 1.5f, damage = 20, red = true, push = 6, cooldown = 3 },
                    new EnemyAttack { name = "flame", kind = AttackKind.FlameWave, windup = .9f, active = .05f, recovery = .5f, minRange = 2, reach = 12, damage = 22, red = true, cooldown = 3.5f },
                    new EnemyAttack { name = "orbs", kind = AttackKind.Orbs, windup = 1f, active = .05f, recovery = .5f, minRange = 2, reach = 12, damage = 16, red = true, cooldown = 6 },
                }
            },
            // Boss'lar kendi planlarına kadar eski komutan çizimi ve bu basit kılıç / ağır vuruş setiyle
            [EnemyRole.Captain] = new EnemyProfile
            {
                title = "Komutan", sheet = "captain", health = 210, guard = 95, speed = 1.7f, keepMin = .9f, keepMax = 1.56f, size = 1.09f,
                attacks = new[]
                {
                    new EnemyAttack { name = "slash", clip = "light1", windup = .3f, active = .3f, recovery = .35f, reach = 1.7f, damage = 19, punish = true },
                    new EnemyAttack { name = "heavy", windup = .5f, active = .25f, recovery = .5f, reach = 1.9f, damage = 25, heavy = true, cooldown = 2 },
                }
            },
            [EnemyRole.Arslan] = new EnemyProfile
            {
                title = "Bayraktar Arslan", sheet = "captain", health = 260, guard = 110, speed = 1.4f, keepMin = 1.6f, keepMax = 2.6f, size = 1.15f,
                poise = true, phaseAt = .5f, phaseShift = "ignite",
                attacks = new[]
                {
                    new EnemyAttack { name = "thrust", windup = .45f, active = .15f, recovery = .5f, reach = 2.7f, damage = 18, punish = true },
                    new EnemyAttack { name = "sweep", windup = .6f, active = .25f, recovery = .8f, reach = 3f, damage = 22, red = true, cooldown = 2, phase = 1 },
                    new EnemyAttack { name = "burnsweep", windup = .6f, active = .25f, recovery = .8f, reach = 3f, damage = 24, red = true, cooldown = 2, phase = 2, patchWidth = 2.6f, patchLife = 1.5f },
                    new EnemyAttack { name = "plant", kind = AttackKind.Summon, windup = .8f, active = .05f, recovery = .6f, reach = 7, summon = EnemyRole.Nefer, summonCount = 2, cooldown = 999 },
                    new EnemyAttack { name = "ignite", kind = AttackKind.Rage, windup = 1f, active = .05f, recovery = .3f },
                }
            },
            [EnemyRole.KorDemir] = new EnemyProfile
            {
                title = "Humbaracıbaşı Kör Demir", sheet = "captain", health = 280, guard = 100, speed = 1.2f, keepMin = 3, keepMax = 6.5f, size = 1.12f,
                poise = true, phaseAt = .5f, phaseShift = "ignite",
                attacks = new[]
                {
                    new EnemyAttack { name = "axe", windup = .45f, active = .15f, recovery = .6f, reach = 1.8f, damage = 20, heavy = true, punish = true },
                    new EnemyAttack { name = "hook", kind = AttackKind.Pull, windup = .4f, active = .15f, recovery = .6f, minRange = 2, reach = 4.5f, damage = 8, cooldown = 3 },
                    new EnemyAttack { name = "grenade", kind = AttackKind.Grenade, windup = .5f, active = .05f, recovery = .5f, minRange = 2, reach = 9, damage = 18, red = true, patchWidth = 1.6f, patchLife = 4, cooldown = 2.5f },
                    new EnemyAttack { name = "oil", kind = AttackKind.Grenade, windup = .7f, active = .05f, recovery = .6f, minRange = 3, reach = 9, damage = 10, red = true, patchWidth = 4.5f, patchLife = 5, cooldown = 6 },
                    new EnemyAttack { name = "ignite", kind = AttackKind.ArenaFire, windup = 1f, active = .05f, recovery = .3f },
                }
            },
            [EnemyRole.Kurtbas] = new EnemyProfile
            {
                title = "Deli Kurtbaş", sheet = "captain", health = 300, guard = 90, speed = 2.6f, keepMin = 1, keepMax = 1.8f, size = 1.12f,
                poise = true, phaseAt = .5f, phaseShift = "howl", phase2Taken = 1.25f, phase2Unstoppable = true,
                attacks = new[]
                {
                    new EnemyAttack { name = "storm", windup = .3f, active = 1.4f, hits = 4, hitGap = .42f, recovery = .5f, reach = 1.6f, damage = 10, punish = true },
                    new EnemyAttack { name = "leapover", kind = AttackKind.LeapOver, active = .7f, recovery = .1f, reach = 2, cooldown = 3 },
                    new EnemyAttack { name = "leapslam", kind = AttackKind.LeapSlam, windup = .4f, active = 1f, recovery = .6f, minRange = 3.5f, reach = 9, radius = 1.6f, damage = 24, red = true, cooldown = 4 },
                    new EnemyAttack { name = "howl", kind = AttackKind.Rage, windup = 1f, active = .05f, recovery = .3f },
                }
            },
            [EnemyRole.KaraMurad] = new EnemyProfile
            {
                title = "Yeniçeri Ağası Kara Murad", sheet = "captain", health = 380, guard = 140, speed = 1.5f, keepMin = 1, keepMax = 1.8f, size = 1.6f, bulk = 2f,
                poise = true, phaseAt = .5f, phaseShift = "throwpala", phase2Speed = 1.3f,
                attacks = new[]
                {
                    new EnemyAttack { name = "combo", windup = .45f, active = 1.25f, hitTimes = new[] { 0f, .45f, 1.1f }, recovery = .6f, reach = 2.4f, damage = 18, punish = true, phase = 1 },
                    new EnemyAttack { name = "charge", windup = .5f, active = .9f, recovery = .8f, minRange = 3, reach = 12, hitReach = 1.5f, dash = 8, damage = 26, red = true, push = 6, cooldown = 5, phase = 1 },
                    new EnemyAttack { name = "grab", windup = .35f, active = .15f, recovery = .7f, reach = 1.5f, damage = 30, red = true, heavy = true, grab = true, cooldown = 3, phase = 1 },
                    new EnemyAttack { name = "quake", kind = AttackKind.FlameWave, windup = .7f, active = .05f, recovery = .6f, minRange = 2.5f, reach = 10, damage = 20, red = true, cooldown = 4, phase = 1 },
                    new EnemyAttack { name = "throwpala", kind = AttackKind.Rage, windup = 1f, active = .05f, recovery = .2f },
                    new EnemyAttack { name = "fists", windup = .25f, active = 1f, hitTimes = new[] { 0f, .42f, .84f }, recovery = .4f, reach = 1.65f, damage = 14, punish = true, phase = 2 },
                    new EnemyAttack { name = "charge2", clip = "charge", windup = .4f, active = .9f, recovery = .3f, minRange = 3, reach = 12, hitReach = 1.5f, dash = 8, damage = 26, red = true, push = 6, cooldown = 4, then = "recharge", phase = 2 },
                    new EnemyAttack { name = "recharge", clip = "charge", windup = .35f, active = .9f, recovery = .8f, hitReach = 1.5f, dash = 8, damage = 26, red = true, push = 6, phase = 2 },
                    new EnemyAttack { name = "grab2", clip = "grab", windup = .3f, active = .15f, recovery = .6f, reach = 1.5f, damage = 30, red = true, heavy = true, grab = true, cooldown = 1.5f, phase = 2 },
                }
            },
            // ---- 2. kısım: goblinler (Docs/specs/2026-10-12-goblin-part2-design.md §3-§5)
            // Yer tutucu profiller: can / boy spec'ten, tek temel saldırı; asıl saldırı setleri sonraki görevlerde bunların yerine geçer.
            // Boy (Karamani = 1): sıradan goblin .68, Kaba 1.0 (gövde 2 kat), Kırçıl .9, Çatal 1.15, Kara Diş 1.1. Çizim: mevcut sayfalar.
            [EnemyRole.Bicakci] = new EnemyProfile
            {
                title = "Bıçakçı", sheet = "duelist", goblin = true, health = 30, guard = 15, speed = 2.2f, keepMin = 1.2f, keepMax = 2f, size = .68f,
                parryStagger = 1.2f, heavyKnockdown = 1.5f,
                attacks = new[]
                {
                    // Sıçrayarak gelen 2'li saplama: seçim mesafesi 2, vuruş mesafesi 1.1; hazırlığın son .2 sn'sinde oyuncunun 1 birim yanına sıçrar.
                    // İkinci vuruş oyuncunun .4 sn'lik dokunulmazlığından sonra iner (.45). Vurunca hemen geri sıçrar
                    new EnemyAttack { name = "stab", windup = .3f, active = .6f, hitGap = .45f, hits = 2, recovery = .15f, reach = 2f, hitReach = 1.1f, leap = 1f, leapTime = .2f, damage = 8, punish = true, then = "hop" },
                    // Yuvarlanıp oyuncunun arkasına geçer (sağlam zemine, arkası yoksa önüne), orada bir kez saplar; 4 sn'de bir
                    new EnemyAttack { name = "flank", kind = AttackKind.LeapOver, active = .45f, recovery = .05f, reach = 2f, landGap = .9f, cooldown = 4, then = "flankstab" },
                    // Arkadan saplama: yalnız dolanmanın ardından zincirle (reach 0: kendiliğinden seçilmez), vuruş mesafesi 1.1.
                    // Beyaz: oyuncu dönüp yüzünü verirse bloklanır (kullanıcı kararı); dönmezse arkadan vurur
                    new EnemyAttack { name = "flankstab", windup = .25f, active = .12f, recovery = .15f, hitReach = 1.1f, damage = 8, then = "hop" },
                    // Geri sıçrama: yalnız saldırıların ardından zincirle çalışır (reach 0: kendiliğinden seçilmez)
                    new EnemyAttack { name = "hop", kind = AttackKind.Backstep, active = .25f, recovery = .1f, dash = -1.7f },
                }
            },
            [EnemyRole.ZehirliOkcu] = new EnemyProfile
            {
                title = "Zehirli Okçu", sheet = "archer", goblin = true, health = 30, guard = 10, speed = 1.8f, keepMin = 6, keepMax = 10, size = .68f, ranged = true,
                heavyKnockdown = 1.5f,
                attacks = new[]
                {
                    new EnemyAttack { name = "backstep", kind = AttackKind.Backstep, active = .3f, recovery = .1f, reach = 2.5f, dash = -2, first = true, cooldown = 2 },
                    new EnemyAttack { name = "dagger", windup = .25f, active = .12f, recovery = .35f, reach = 1.2f, damage = 8 },
                    // Zehirli ok: 8 hasar, ardından 3 sn boyunca saniyede 3 zehir
                    new EnemyAttack { name = "arrow", clip = "shoot", kind = AttackKind.Arrow, windup = .45f, active = .05f, recovery = .4f, minRange = 2, reach = 11, damage = 8, poisonDamage = 3, poisonSeconds = 3, cooldown = 1.2f },
                    new EnemyAttack { name = "volley", kind = AttackKind.Volley, windup = .6f, active = .05f, recovery = .5f, minRange = 4, reach = 11, damage = 12, red = true, cooldown = 3 },
                }
            },
            [EnemyRole.Pusucu] = new EnemyProfile
            {
                title = "Pusucu", sheet = "duelist", goblin = true, health = 40, guard = 20, speed = 1.8f, keepMin = .8f, keepMax = 1.2f, size = .68f, heavyKnockdown = 1.5f,
                attacks = new[]
                {
                    // Pusudaki Pusucu'nun atlayışı: hazırlık = gözlerin parladığı .5 sn uyarı (hâlâ gizli); sonra oyuncunun o anki x'ine atlar (kırmızı).
                    // active = uçuş süresi; ıskalayıp yere çakılırsa recovery (1 sn) gerçek toparlanmadır, vurduysa kısalır. reach 0: yerde kendiliğinden seçilmez
                    new EnemyAttack { name = "pounce", kind = AttackKind.Pounce, windup = .5f, active = .5f, recovery = 1f, damage = 22, red = true },
                    // İki hançerle 3'lü kombo (7 + 7 + 7); vuruşlar .45 sn arayla (oyuncunun .4 sn'lik dokunulmazlığından sonra); savrulan oyuncuyu
                    // yavaşça (toplam .5 birim) izler ki üç vuruş da değsin; ardından hızlı geri sıçrayış
                    new EnemyAttack { name = "daggers", windup = .3f, active = 1.05f, hitGap = .45f, hits = 3, recovery = .3f, reach = 1.3f, dash = .5f, damage = 7, punish = true, then = "backstep" },
                    new EnemyAttack { name = "backstep", kind = AttackKind.Backstep, active = .22f, recovery = .08f, dash = -1.7f },
                }
            },
            [EnemyRole.GoblinKalkanli] = new EnemyProfile
            {
                title = "Kalkanlı Mızrakçı", sheet = "shield", goblin = true, health = 70, guard = 60, speed = 1.2f, keepMin = 1.2f, keepMax = 2f, size = .68f,
                shielded = true, turnDelay = .6f, poise = true, pairGap = .9f,
                attacks = new[]
                {
                    new EnemyAttack { name = "thrust", windup = .4f, active = .15f, recovery = .45f, reach = 2.2f, damage = 12 },
                    new EnemyAttack { name = "bash", windup = .25f, active = .12f, recovery = .4f, reach = 1.2f, damage = 8, pushBack = 1.5f, staminaDrain = 20, punish = true, cooldown = 1.5f },
                }
            },
            [EnemyRole.Comlekci] = new EnemyProfile
            {
                title = "Ateş Çömlekçisi", sheet = "duelist", goblin = true, health = 35, guard = 15, speed = 1.6f, keepMin = 1.4f, keepMax = 5.5f, size = .68f, ranged = true, heavyKnockdown = 1.5f,
                attacks = new[]
                {
                    // Yanan yağ çömleği: kavisli atış (Grenade), düştüğü yer önceden işaretli. Alev alanı 2 geniş, 4 sn, saniyede 6 yanık
                    // (yanık .5 sn'de bir vurur: patchDamage 3 = saniyede 6). Düşen çömlek 10 kırmızı hasar verir
                    new EnemyAttack { name = "firepot", kind = AttackKind.Grenade, windup = .6f, active = .05f, recovery = .6f, minRange = 2.5f, reach = 9, damage = 10, red = true, patchWidth = 2, patchLife = 4, patchDamage = 3, cooldown = 4 },
                    // Yakında çömlekle vurur: 10 hasar (beyaz) ve kırılan çömlekten kısa (.8 sn) 1 genişlikte alev
                    new EnemyAttack { name = "potsmash", windup = .35f, active = .15f, recovery = .45f, reach = 1.3f, damage = 10, patchWidth = 1, patchLife = .8f, patchDamage = 3, punish = true },
                }
            },
            [EnemyRole.Kaba] = new EnemyProfile
            {
                title = "Kaba", sheet = "captain", goblin = true, health = 130, guard = 100, speed = 1f, keepMin = 0, keepMax = 1.2f, size = 1f, bulk = 2f,
                poise = true, poiseAlways = true,
                attacks = new[]
                {
                    // Ağır iniş: bloklayanın dayanıklılığından 35 düşer
                    new EnemyAttack { name = "cleaver", windup = .6f, active = .15f, recovery = .8f, reach = 1.9f, damage = 24, heavy = true, blockDrain = 35 },
                    new EnemyAttack { name = "chainsweep", windup = .65f, active = .25f, recovery = .9f, reach = 3.2f, damage = 22, red = true, cooldown = 3 },
                    new EnemyAttack { name = "grab", windup = .4f, active = .15f, recovery = .8f, reach = 1.4f, damage = 26, red = true, heavy = true, grab = true, cooldown = 3 },
                }
            },
            [EnemyRole.Kircil] = new EnemyProfile
            {
                title = "Kan Şamanı Kırçıl", sheet = "captain", goblin = true, health = 200, guard = 50, speed = 1.2f, keepMin = 4, keepMax = 8, size = .9f,
                halfBoss = true, ranged = true, phaseAt = .5f, phaseShift = "bloodritual",
                attacks = new[]
                {
                    // Köşeye sıkışınca (oyuncu 1.2 içinde, arkası duvar / kenar / çukura 2 birim) asayı yere vurur: kırmızı itme dalgası
                    new EnemyAttack { name = "repel", kind = AttackKind.Slam, windup = .5f, active = .12f, recovery = .7f, reach = 1.2f, hitReach = 1.9f, damage = 14, red = true, push = 6, cornered = true, first = true, cooldown = 3 },
                    new EnemyAttack { name = "staff", windup = .3f, active = .6f, hitGap = .45f, hits = 2, recovery = .4f, reach = 1.6f, damage = 12, punish = true },
                    // Kara lanet: oyuncunun yerinde işaret, .8 sn sonra yarıçap 1.5'lik diken halkası (kırmızı); ikinci evrede ikincisi .6 sn sonra
                    new EnemyAttack { name = "curse", kind = AttackKind.Curse, windup = .7f, active = .05f, recovery = .5f, minRange = 2, reach = 10, damage = 18, red = true, radius = 1.5f, cooldown = 4 },
                    // Ruh kurtları: her evrede bir kez
                    new EnemyAttack { name = "wolves", kind = AttackKind.Summon, windup = .8f, active = .05f, recovery = .6f, minRange = 2.5f, reach = 9, summon = EnemyRole.RuhKurdu, summonCount = 2, cooldown = 999 },
                    // Kan bağı: 6 birim içindeki goblinlerin canının dörtte biri (kendisi hariç); yakında canı yarıdan az olan varsa tercih edilir
                    new EnemyAttack { name = "bloodbond", kind = AttackKind.Heal, windup = .7f, active = .05f, recovery = .5f, reach = 12, cooldown = 8 },
                    new EnemyAttack { name = "fogstep", kind = AttackKind.Teleport, far = true, windup = .4f, active = .05f, recovery = .4f, reach = 2.6f, cooldown = 5 },
                    new EnemyAttack { name = "bloodritual", kind = AttackKind.Rage, windup = 1f, active = .05f, recovery = .3f },
                }
            },
            // Domuz Binicisi Çatal (spec §4.2): binekli evrede duruşlu (hafif vuruş sendeletmez), boydan boya hücum; canı yarıya inince
            // atlar, yaya dövüşçü olur (hız 1.6 x 1.5 = 2.4, duruş yok, boy .72). Domuz ayrı bir düşman olarak doğar (Domuz)
            [EnemyRole.Catal] = new EnemyProfile
            {
                title = "Domuz Binicisi Çatal", sheet = "captain", goblin = true, health = 180, guard = 80, speed = 1.6f, keepMin = 1.6f, keepMax = 2.2f, size = 1.15f,
                halfBoss = true, poise = true, poiseAlways = true, phase2NoPoise = true, phase2Size = .72f, phase2Speed = 1.5f, wakeRange = 90,
                phaseAt = .5f, phaseShift = "dismount",
                attacks = new[]
                {
                    // Hücum: oyuncunun 1 birim ötesine kadar koşar (sağlam zeminde kalır), döner, bir kez daha geri koşar. Koşu süresi mesafeden gelir
                    new EnemyAttack { name = "charge", kind = AttackKind.Charge, windup = .6f, active = 1f, recovery = .35f, minRange = 4, reach = 90, hitReach = 1.3f, damage = 24, push = 6, red = true, cooldown = 6, then = "chargeback", phase = 1 },
                    new EnemyAttack { name = "chargeback", clip = "charge", kind = AttackKind.Charge, windup = .45f, active = 1f, recovery = .9f, hitReach = 1.3f, damage = 24, push = 6, red = true, phase = 1 },
                    new EnemyAttack { name = "lance", windup = .45f, active = .15f, recovery = .5f, reach = 2.8f, damage = 16, punish = true, phase = 1 },
                    // Şahlanıp yere vurur: çevresinde yarıçap 2'lik kırmızı şok
                    new EnemyAttack { name = "rear", kind = AttackKind.Slam, windup = .6f, active = .12f, recovery = .8f, reach = 2, damage = 20, red = true, cooldown = 3, phase = 1 },
                    // Binekten atlayış: 1 sn, dokunulmaz; domuzun yanına (1.5 birim) iner, domuz yerinde doğar
                    new EnemyAttack { name = "dismount", kind = AttackKind.Dismount, windup = .1f, active = .6f, recovery = .3f },
                    // Yaya: 3 vuruşluk mızrak kombosu (vuruşlar .45 sn arayla), ardından geri adım
                    new EnemyAttack { name = "spearcombo", windup = .3f, active = 1.05f, hitGap = .45f, hits = 3, recovery = .4f, reach = 2.2f, damage = 10, punish = true, then = "backstep", phase = 2 },
                    new EnemyAttack { name = "backstep", kind = AttackKind.Backstep, active = .25f, recovery = .1f, dash = -1.8f, phase = 2 },
                }
            },
            // Oymak Beyi Kara Diş (spec §5, birinci evre): yalnız ve hızlı dövüşen çift palalı düellocu. Her saldırının okunur bir hazırlığı
            // ve bir ceza penceresi var. Taht salonu iki ekran geniş: uyanma menzili bütün salon. İkinci evre (%50, §5.4): kükreme, pala fırtınası, iki turlu üçgen,
            // 5 top, çekmeden sonra kesin kombo, 2 sn'de bir ışınlanma, 4-5 saldırıda bir 1.5 sn nefeslenme
            [EnemyRole.KaraDis] = new EnemyProfile
            {
                title = "Oymak Beyi Kara Diş", sheet = "captain", goblin = true, health = 420, guard = 80, speed = 3.2f, keepMin = 1f, keepMax = 1.7f, size = 1.1f,
                poise = true, phaseAt = .5f, phaseShift = "roar", wakeRange = 60,
                attacks = new[]
                {
                    // Çift pala kombosu: sağ-sol çapraz 4 kesik (.45 sn arayla), her biri ayrı savuşturulur; yalnız dördüncüsü savuşturulursa 1.4 sn sendeler.
                    // Savrulan oyuncuyu yavaşça (toplam .8 birim) izler ki dört vuruş da değsin
                    new EnemyAttack { name = "combo", windup = .35f, active = 1.5f, hitTimes = new[] { 0f, .45f, .9f, 1.35f }, hits = 4, recovery = .5f, reach = 1.8f, dash = .8f, damage = 12, punish = true, lastParry = true, parryStagger = 1.4f },
                    // Yaklaştırmayan yatay kesik: kısa çömeliş (.35 sn), sonra kendi çevresinde yarıçap 2.2 (kırmızı: zıplama ya da geri çekilme)
                    new EnemyAttack { name = "spin", kind = AttackKind.Slam, windup = .35f, active = .12f, recovery = .5f, reach = 2.2f, damage = 20, red = true, cooldown = 2.5f },
                    // X atılışı: paları göğsünde çaprazlar, oyuncunun içinden 4 birim atılıp arkasında durur (sağlam zeminde); savuşturulursa 1 sn sürçer
                    new EnemyAttack { name = "xdash", kind = AttackKind.Charge, windup = .35f, active = .4f, recovery = .45f, minRange = 1.2f, reach = 2.8f, hitReach = .8f, dashThrough = 4, damage = 16, parryStagger = 1, cooldown = 3 },
                    // Yükselen kesik: yalnız oyuncu üstündeyken (ayakları 1.2'den yukarıda, yatayda 2 içinde); yukarı doğru keser
                    new EnemyAttack { name = "risingcut", windup = .3f, active = .15f, recovery = .45f, reach = 1.8f, damage = 16, above = true, cooldown = 2 },
                    // Geri ışınlanma: kızıl kor tozu bırakıp 3 birim geriye (sağlam zemine); 3 sn'de bir. Oyuncu dibine girince ya da savuşturulunca
                    new EnemyAttack { name = "blink", kind = AttackKind.Blink, windup = .12f, active = .05f, recovery = .28f, reach = 1, landGap = 3, cooldown = 3, phase2Cooldown = 2 },
                    // Üçgen hava saldırısı (kırmızı): geri-yukarı sıçrar, asılı kalıp parlar, oyuncuya çapraz dalar (18), seker, yine asılı kalıp parlar,
                    // oyuncunun yeni yerine çakılır (22, şok yarıçapı 1.2); sonra 1.2 sn yerde açık kalır (recovery)
                    new EnemyAttack { name = "triangle", kind = AttackKind.Triangle, windup = .35f, active = 1.85f, recovery = 1.2f, minRange = 2.5f, reach = 9, damage = 18, damage2 = 22, radius = 1.2f, red = true, cooldown = 7 },
                    // Kaya sekmesi: yakındaki sıçrama kayasına sıçrar, oradan üçgen saldırıya geçer
                    new EnemyAttack { name = "rockleap", kind = AttackKind.RockLeap, windup = .2f, active = .55f, recovery = .05f, minRange = 3, reach = 14, cooldown = 10, then = "triangle" },
                    // Çekme büyüsü (kara zincir, kırmızı): .6 sn hazırlıkta gözleri kızıl yanar, sonra oyuncuyu en çok 6 birim kendine çeker; ardından hemen
                    // yatay kesik ya da kombo. Hazırlıkta kaçış yapılırsa boşa çıkar, .8 sn açık kalır
                    new EnemyAttack { name = "pull", kind = AttackKind.Pull, spell = true, windup = .6f, active = .25f, recovery = .05f, minRange = 2, reach = 7, red = true, cooldown = 6 },
                    // Gök ateşi (kırmızı): palaları göğe kaldırıp 1 sn yerinde durur; 3 ateş topu .5 sn arayla, her biri oyuncunun o anki yerine
                    // düşer, yeri .7 sn önce kızıl halkayla belli olur
                    new EnemyAttack { name = "skyfire", kind = AttackKind.SkyFire, windup = .3f, active = .05f, recovery = .65f, minRange = 2.5f, reach = 14, hits = 3, phase2Hits = 5, damage = 16, radius = .9f, red = true, cooldown = 7 },
                    // İkinci evre: pala fırtınası. 6 vuruşluk, giderek hızlanan çapraz kesikler (aralar .5 / .45 / .42 / .42 / .42), her biri 10;
                    // son vuruş kırmızı, aşağı doğru ağır iniş (22). Ak vuruşlar savuşturulur ama onu durdurmaz; sonuncudan önce kızıl parıltı
                    new EnemyAttack { name = "storm", windup = .4f, active = 2.33f, hitTimes = new[] { 0f, .5f, .95f, 1.37f, 1.79f, 2.21f }, hits = 6, recovery = .6f, reach = 1.8f, dash = 1f, damage = 10, damage2 = 22, lastRed = true, lastParry = true, cooldown = 6, phase = 2 },
                    // Evre geçişi: göğsündeki dövme alevlenir, diz çöküp kükrer (1 sn, dokunulmaz)
                    new EnemyAttack { name = "roar", kind = AttackKind.Rage, windup = .9f, active = .05f, recovery = .05f },
                    // Nefeslenme (ikinci evre): 4-5 saldırıda bir palalarını yere dayayıp 1.5 sn soluklanır, saldırmaz. Seçilmez (menzil yok), sayaçla gelir
                    new EnemyAttack { name = "rest", kind = AttackKind.Rest, active = 1.5f, cooldown = 0, phase = 2 },
                }
            },
            // Ruh kurdu: Kırçıl'ın çağırdığı yarı saydam kurt; 6 sn yaşar, hızlı, tek vuruşla düşer. Kendiliğinden doğmaz
            [EnemyRole.RuhKurdu] = new EnemyProfile
            {
                title = "Ruh Kurdu", sheet = "duelist", goblin = true, health = 1, guard = 10, speed = 3, keepMin = 0, keepMax = .8f, size = .6f,
                attacks = new[]
                {
                    new EnemyAttack { name = "bite", windup = .25f, active = .12f, recovery = .3f, reach = 1.2f, damage = 8, cooldown = .8f },
                }
            },
            // Çatal'ın domuzu: binicisiz kolay bir düşman. Ağır vuruşla yere serilir (1.5 sn), duruşu yok; sürü lideri değil, kan bağıyla iyileşmez
            [EnemyRole.Domuz] = new EnemyProfile
            {
                title = "Domuz", sheet = "captain", goblin = true, health = 45, guard = 20, speed = 2.6f, keepMin = .5f, keepMax = 1.2f, size = .8f, bulk = 1.6f,
                heavyKnockdown = 1.5f,
                attacks = new[]
                {
                    new EnemyAttack { name = "charge", windup = .5f, active = .6f, recovery = .7f, minRange = 2.5f, reach = 6, hitReach = 1.5f, dash = 5, damage = 16, push = 5, red = true, cooldown = 3 },
                    new EnemyAttack { name = "gore", windup = .3f, active = .12f, recovery = .5f, reach = 1.3f, damage = 10, punish = true },
                }
            },
        };
    }
}
