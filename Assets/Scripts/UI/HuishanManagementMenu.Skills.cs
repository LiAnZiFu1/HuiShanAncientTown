using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static HuishanShopWidgets;
using static HuishanPanelKit;

public sealed partial class HuishanManagementMenu
{
    private Button[] skillCharacters;
    private readonly HuishanSkillMeter[] meters = new HuishanSkillMeter[3];
    private readonly TMP_Text[] effects = new TMP_Text[3];
    private Image character;
    private TMP_Text personName, occupation, introduction;
    private string selectedCharacter;

    private void BuildSkills()
    {
        var root = ui.Window(skillsPanel,"角色技能","手艺",1000,526);
        skillCharacters = new Button[1+shop.BusinessConfig.ApprenticeLimit];
        for (int i=0; i<skillCharacters.Length; i++)
        {
            int tab = i;
            skillCharacters[i] = ui.Tab(root,i==0 ? "主角" : "学徒",226+i*107,99,()=>SelectSkills(tab));
        }

        var page = ui.Card(root,"人物档案",24,97,296,393);
        ui.Picture(page,"时景0",2,2,292,62);
        character = ui.Box(page,"全身像",84,23,128,160,Color.white);
        personName = ui.Label(page,"",0,190,296,43,28,Ink,true);
        ui.Box(page,"岗位底色",74,244,148,38,Jade);
        occupation = ui.Label(page,"",74,244,148,38,20,Rice,true);
        introduction = ui.Label(page,"",23,294,250,84,19,Quiet);

        for (int i=0; i<3; i++)
        {
            var row = ui.Card(root,SkillNames[i]+"详情",337,97+i*136,638,121);
            ui.Box(row,"标色",2,2,7,117,SkillColors[i]);
            meters[i] = new HuishanSkillMeter(ui,row,30,10,580,i);
            effects[i] = ui.Label(row,"",30,52,590,33,21,Ink);
            string source = i==0 ? "走路积累经验" : i==1 ? "完成备泥、制坯或彩绘积累经验" : "收银或导购成交积累经验";
            ui.Label(row,source,30,85,584,30,17,Quiet);
        }
    }

    private void SelectSkills(int tab)
    {
        var roster = shop.Business.Hired;
        selectedCharacter = tab>0 && tab<=roster.Count ? roster[tab-1].id : null;
        RefreshSkills();
    }

    private void RefreshSkills()
    {
        var business = shop.Business;
        int selected = 0;
        for (int i=1;i<skillCharacters.Length;i++)
        {
            var tab = skillCharacters[i];
            bool present = i<=business.Hired.Count;
            tab.gameObject.SetActive(present);
            if (!present) continue;
            var member = business.Hired[i-1];
            tab.GetComponentInChildren<TMP_Text>(true).text = business.Profile(member.id).displayName;
            if (member.id==selectedCharacter) selected = i;
        }
        for (int i=0;i<skillCharacters.Length;i++) Select(skillCharacters[i],i==selected);

        var person = selected==0 ? null : business.Hired[selected-1];
        var profile = person==null ? null : business.Profile(person.id);
        selectedCharacter = person?.id;
        character.sprite = ui.Portrait(profile?.displayName);
        personName.text = profile?.displayName ?? "主角";
        occupation.text = person==null ? "泥人铺店主" : RoleDescriptions[(int)person.role];
        introduction.text = profile?.introduction ?? "在惠山直街打理一家泥人铺。做泥人，也把手艺教给学徒。";

        var skills = person?.skills ?? business.PlayerSkills;
        var system = business.SkillSystem;
        for (int i=0;i<meters.Length;i++) meters[i].Show(system,skills);
        Vector2 chance = system.QualityChances(skills,shop.Supplies.PaintBonus);
        effects[0].text = $"移动速度 {Modifier(system.MovementBonus(skills))}";
        effects[1].text = $"工序耗时 {Modifier(system.CraftReduction(skills), true)}     精良 {Percent(chance.x)}   ·   珍品 {Percent(chance.y)}";
        effects[2].text = $"本人收银收入 {Modifier(system.SpeechBonus(skills))}";
    }

    // 初始等级没有增减时显示基础值，避免出现容易误读的负零。
    private static string Modifier(float value, bool reduction = false)
    {
        if (Mathf.RoundToInt(value*100f) == 0) return "无加成";
        return (reduction ? "-" : "+") + Percent(value);
    }

    private static string Percent(float value) => $"{Mathf.RoundToInt(value*100f)}%";
}
