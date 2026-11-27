using UnityEngine;

namespace KaramaniReborn
{
    public static class AlmosChapterLayout
    {
        public static readonly float[] Checkpoints = { 6, 100.8f, 331.2f, 468 };
        public static readonly string[] CheckpointNames = { "Dönüş yolu", "Kasaba sırtı", "Sessiz depo avlusu", "Doğu suru" };
        public static readonly float[] Investigations = { 221, 397, 516 };
        public static readonly string[] Goals = { "Kasabada yaşam belirtisi ara.", "Meydandaki yangın ve saldırı izlerini incele.", "Doğu yoluna uzanan izleri karşılaştır.", "Doğu çıkışındaki yağmacıları aş. İzlerin peşinden git." };
        public static readonly string[] Observations = {
            "Hiçbir yaşam belirtisi yok. Burada kimse sağ kalmamış. Meydana bakmalıyım.",
            "Yangın ve saldırı izleri birbirine karışmış. Bunlar kimin yaptığını söylemiyor.",
            "Ayak ve teker izleri doğu yoluna uzanıyor. Takip edebileceğim tek yön bu."
        };
        public readonly struct Spawn
        {
            public readonly string id; public readonly float x, left, right; public readonly EnemyRole role;
            public Spawn(string id, float x, EnemyRole role, float left, float right)
            { this.id = id; this.x = x; this.role = role; this.left = left; this.right = right; }
        }
        public static readonly Spawn[] Enemies = {
            new Spawn("gate-1",183,EnemyRole.Nefer,179,189), new Spawn("gate-2",187,EnemyRole.Nefer,179,189),
            new Spawn("stone-1",258,EnemyRole.Nefer,254.5f,265), new Spawn("stone-2",262,EnemyRole.Spearman,254.5f,265),
            new Spawn("store-1",296,EnemyRole.Nefer,294.8f,301), new Spawn("store-2",299,EnemyRole.Archer,294.8f,301),
            new Spawn("aqueduct-1",366,EnemyRole.Spearman,364.5f,372), new Spawn("aqueduct-2",370,EnemyRole.Nefer,364.5f,372),
            new Spawn("court-1",444,EnemyRole.Nefer,442.5f,449), new Spawn("court-2",447,EnemyRole.Archer,442.5f,449),
            new Spawn("wall-1",499,EnemyRole.Spearman,497,505), new Spawn("wall-2",503,EnemyRole.Nefer,497,505),
            new Spawn("exit-1",538,EnemyRole.Nefer,536,541), new Spawn("exit-2",540,EnemyRole.Nefer,536,541)
        };
        public static readonly Vector2[] Keepsakes = {
            new Vector2(246,AlmosTraversal.Floor), new Vector2(286,AlmosTraversal.Floor+AlmosTraversal.GalleryHeight),
            new Vector2(334,AlmosTraversal.Floor+AlmosTraversal.UpperGalleryHeight), new Vector2(434,AlmosTraversal.Floor+AlmosTraversal.UpperGalleryHeight)
        };
        public static readonly string[] KeepsakeNames = { "İşlenmiş mendil", "Kırık ahşap oyuncak", "Hekimin hasta notları", "Yol teslim kaydı" };
        public static readonly string[] KeepsakeNotes = {
            "Bir evin gündelik hatırası. Sahibini kurtaramadım; hatırasını burada bırakmayacağım.",
            "Küçük bir oyuncak. Bu sokakların bir zamanlar nasıl yaşadığını hatırlatıyor.",
            "Hasarlı hasta notları. İsimler, ilaç ölçüleri ve iyileşme tarihleri... Katilin izini vermiyor.",
            "Sıradan bir teslim kaydı. Günlük yollar ve yükler yazılı; gizli bir işaret yok."
        };
        public static string Area(float x) => x < 86.4f ? "DÖNÜŞ PATİKASI" : x < 144 ? "KASABA SIRTI" : x < 230.4f ? "KASABA GİRİŞİ" : x < 350 ? "YANMIŞ SOKAKLAR" : x < 461.4f ? "MEYDAN VE SU KEMERİ" : "DOĞU YOLU";
    }
}
