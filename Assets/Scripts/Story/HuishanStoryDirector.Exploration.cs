using UnityEngine;
using UnityEngine.SceneManagement;

// 演员由所属的探索分区托管。卸载地图也会带走角色，本场景不留下导览标记。
public sealed partial class HuishanStoryDirector
{
    private Transform guest;
    private string encounter;
    private int today, slot;
    private int offeredDay;

    internal void SetTime(int day, int period)
    {
        today = day;
        slot = period;
    }

    internal void Explore(HuishanOutingArea area, Vector2 player, bool interact, HuishanInteractionHints hints)
    {
        string map = area.gameObject.scene.name;
        bool night = slot == HuishanStreetDay.LastSlot;
        Vector2 origin = area.CameraPosition;
        bool onBridge = map == "惠山古镇宝善桥" && Mathf.Abs(player.y-origin.y) < .85f;
        if (night && onBridge && Step == "bridge")
        {
            hints.Clear();
            film.Play("bridge", _ => Complete());
            return;
        }
        if (night && onBridge && AtShow && ActivePartner() != null && offeredDay != today)
        {
            offeredDay = today;
            film.Play("signature", i => { if (i == 0) Finale(today, 3); }, "一起署名", "自己去听");
            return;
        }

        // 以各区底板左上角为原点，保持和地图草图一致的 24 像素单位。
        string key = null;
        string person = null;
        Vector2 px = default;
        switch (map)
        {
            case "惠山古镇西岸与祠堂" when Step == "sun" || Step == "cat":
                key = Step; person = "孙师傅"; px = new Vector2(473,582); break;
            case "惠山古镇北横街与寄畅园" when Step == "clues" && !night && !summer.garden:
                key = "garden"; person = "陆遥"; px = new Vector2(374,574); break;
            case "惠山古镇阿炳雕像" when night && (AtShow || (Step == "clues" && !summer.rehearsal)):
                key = AtShow ? "show" : "practice"; person = "陆遥"; px = new Vector2(372,267); break;
            case "惠山古镇现代商业区" when Step == "clues" && night && summer.rehearsal && !summer.taps:
                key = "listen"; person = "顾晴"; px = new Vector2(444,288); break;
        }

        if (guest && (key != encounter || guest.gameObject.scene != area.gameObject.scene))
        {
            Destroy(guest.gameObject);
            guest = null;
        }
        // 任务人物只在自己的交互范围内优先，街区其余位置仍可与路人和商户交谈。
        if (person == null)
        {
            HuishanNeighbor.Prompt(area, player, interact, hints, view);
            return;
        }
        if (!guest)
        {
            encounter = key;
            guest = new GameObject(person).transform;
            SceneManager.MoveGameObjectToScene(guest.gameObject, area.gameObject.scene);
            guest.SetParent(area.transform, true);
            var pos = origin + Vector2.Scale(new Vector2(1,-1), px / 24f - area.MapSize * .5f);
            guest.position = pos;
            var actor = guest.gameObject.AddComponent<SpriteRenderer>();
            actor.sprite = film.Actor(person);
            actor.sortingOrder = 12;
            HuishanWalker.Dress(guest,HuishanWalker.Portrait(person));
        }
        bool close = Vector2.Distance(player, guest.position) < 1.65f;
        if (!close)
        {
            HuishanNeighbor.Prompt(area, player, interact, hints, view);
            return;
        }
        hints.ShowWork(null, null, null);
        hints.ShowTalk(guest, "E", person);
        if (!interact) return;
        hints.Clear();
        switch (key)
        {
            case "sun": film.Play(key, _ => Complete()); break;
            case "cat":
                if (shop.StoryStock(FigurineKind.SilkwormCat) == 0)
                {
                    film.Play("remind", null);
                    return;
                }
                film.Play(key, i => film.Play("cat"+i, _ =>
                {
                    if (!shop.Deliver(FigurineKind.SilkwormCat, 1)) return;
                    summer.catEyes = i+1;
                    shop.Credit(12);
                    Complete();
                }), "低头看书", "抬头望月");
                break;
            case "garden":
                film.Play(key, i =>
                {
                    summer.waterBase = i == 0;
                    summer.garden = true;
                    CheckClues();
                }, "借一道水纹", "取一角回廊");
                break;
            case "practice":
                film.Play(key, _ => { summer.rehearsal = true; NotifyProgressChanged(); });
                break;
            case "listen":
                film.Play(key, i => film.Play("ask"+i, _ => { summer.taps = true; CheckClues(); }),
                    "您也会拉？", "这儿听得清吗？");
                break;
            case "show": Finale(today, 1); break;
        }
    }

    private void CheckClues()
    {
        if (summer.garden && summer.taps) Complete();
        else NotifyProgressChanged();
    }
}
