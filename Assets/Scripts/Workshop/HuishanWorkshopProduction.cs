using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class HuishanWorkshopProduction
{
    private readonly HuishanBusiness business;
    private readonly Transform playerHands;
    private readonly Action<string> notice;
    private readonly Action<FigurineKind, FigurineQuality> store;
    private HuishanWorkshopRoom room;
    private HuishanWorkpiece piece;
    private IReadOnlyList<HuishanApprenticeActor> crew;
    private HuishanApprenticeActor helper;
    private bool playerCarries;
    private bool helperCarries;
    private float helperDelay;
    private float remaining;
    private float duration;

    internal HuishanCraftStep Next { get; private set; }
    internal FigurineKind Kind { get; private set; }
    internal FigurineQuality Quality { get; private set; }
    internal bool PlayerBusy => remaining > 0f && helper == null;
    private HuishanCharacterSkills OperatorSkills => helper == null ? business.PlayerSkills : helper.Skills;

    internal HuishanWorkshopProduction(HuishanBusiness business, Transform playerHands,
        Action<string> notice, Action<FigurineKind, FigurineQuality> store)
    {
        this.business = business;
        this.playerHands = playerHands;
        this.notice = notice;
        this.store = store;
    }

    private HuishanCraftStep Source => Next switch
    {
        HuishanCraftStep.ShapeBlank => HuishanCraftStep.PrepareClay,
        HuishanCraftStep.Paint => HuishanCraftStep.ShapeBlank,
        HuishanCraftStep.Store => HuishanCraftStep.Paint,
        _ => HuishanCraftStep.PrepareClay
    };

    internal void Restore(HuishanCraftStep step, FigurineKind kind, FigurineQuality quality)
    {
        DiscardSceneObject();
        Next = step;
        Kind = kind;
        Quality = quality;
    }

    internal void Enter(HuishanWorkshopRoom stage, IReadOnlyList<HuishanApprenticeActor> apprentices)
    {
        room = stage;
        crew = apprentices;
        if (Next != HuishanCraftStep.None && piece == null)
            piece = room.CreateWorkpiece();
        ParkPiece();
        ShowNext();
        notice(Next == HuishanCraftStep.None ? "到备泥台按 E 选泥人。做完后用 E 取件、搬运和加工。"
            : $"继续制作{HuishanWarehouse.NameOf(Kind)}。");
    }

    internal void Leave()
    {
        if (room == null)
            return;

        // 收工时把携带中的工件放回对应工作台。已完成的外观留在作坊，下一时段可续做。
        remaining = 0f;
        ResetCarriers();
        ParkPiece();
        room.ShowProgress(HuishanCraftStep.None);
        room = null;
        crew = null;
    }

    private void ResetCarriers()
    {
        playerCarries = false;
        helperCarries = false;
        if (helper != null)
            helper.ShowTask("候工");
        helper = null;
        if (room != null)
            helperDelay = room.AssistDelay;
    }

    private void DiscardSceneObject()
    {
        if (piece != null)
        {
            piece.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(piece.gameObject);
        }
        piece = null;
    }

    private void ParkPiece()
    {
        if (piece == null)
            return;
        piece.Show(Kind, Next);
        piece.PlaceAt(room.Socket(Source));
    }

    internal bool Use(Vector2 position, float radiusSquared)
    {
        var near = room.StepInReach(position, radiusSquared);
        if (Next == HuishanCraftStep.None)
            return near == HuishanCraftStep.PrepareClay;

        if (remaining > 0f || helperCarries)
            return false;

        if (playerCarries)
        {
            if (near == Next)
            {
                playerCarries = false;
                if (Next == HuishanCraftStep.Store)
                    Store();
                else
                    StartStep();
            }
            return false;
        }

        if (near != Source)
            return false;

        ResetCarriers();
        if (Next == HuishanCraftStep.PrepareClay)
        {
            StartStep();
        }
        else
        {
            playerCarries = true;
            piece.PlaceAt(playerHands);
            notice($"已拿起{piece.gameObject.name}。");
        }
        return false;
    }

    internal void SelectRecipe(FigurineKind kind, Vector2 position, float radiusSquared)
    {
        if (room == null || Next != HuishanCraftStep.None || (uint)kind >= HuishanWarehouse.CraftKindCount ||
            room.StepInReach(position, radiusSquared) != HuishanCraftStep.PrepareClay)
            return;

        Kind = kind;
        Next = HuishanCraftStep.PrepareClay;
        piece = room.CreateWorkpiece();
        ParkPiece();
        StartStep();
    }

    internal string Hint(Vector2 position, float radiusSquared)
    {
        HuishanCraftStep near = room.StepInReach(position, radiusSquared);
        if (Next == HuishanCraftStep.None)
            return near == HuishanCraftStep.PrepareClay ? "E  选择泥人并备泥" : "下一步  ·  到备泥台选泥人";

        string target = HuishanWorkshopRoom.StepName(Next);
        if (remaining > 0f)
            return helper == null ? $"{target}中" : $"{helper.Profile.displayName}  ·  {target}中";
        if (helperCarries)
            return $"{helper.Profile.displayName}正在搬运  ·  {target}";
        if (playerCarries)
            return near == Next ? $"E  放下并{target}" : $"搬运工件  ·  前往{target}";
        if (near == Source)
            return Next == HuishanCraftStep.PrepareClay ? "E  继续备泥" : "E  拿起工件";
        return $"到{HuishanWorkshopRoom.StepName(Source)}台取工件  ·  下一步{target}";
    }

    private void StartStep()
    {
        piece.PlaceAt(room.Socket(Next));
        duration = remaining = business.SkillSystem.StepSeconds(Next, OperatorSkills);
        if (helper != null)
            helper.ShowTask(HuishanWorkshopRoom.StepName(Next));
        notice($"正在给{HuishanWarehouse.NameOf(Kind)}{HuishanWorkshopRoom.StepName(Next)}。");
        ShowNext();
    }

    internal void Tick(float delta)
    {
        if (remaining > 0f)
        {
            remaining = Mathf.Max(0f, remaining - delta);
            if (remaining > 0f)
            {
                float progress = 1f - remaining / duration;
                piece.AnimateWork(progress);
                ShowNext(progress);
            }
            else
            {
                FinishStep();
            }
            return;
        }

        if (Next == HuishanCraftStep.None || playerCarries || crew.Count == 0 || (helperDelay -= delta) > 0f)
            return;

        if (helper == null)
            helper = ClosestHelper(room.InteractionPoint(Source));

        HuishanCraftStep destination = helperCarries ? Next : Source;
        helper.ShowTask(helperCarries ? "搬运工件" : "去取工件");
        if (!HuishanShopCrew.WalkAlongAisle(helper, room.HelperPoint(destination), room.AisleY, delta))
            return;

        if (!helperCarries && Source != Next)
        {
            helperCarries = true;
            piece.PlaceAt(helper.Hands);
            notice($"{helper.Profile.displayName}接手工件，正送往{HuishanWorkshopRoom.StepName(Next)}台。");
            return;
        }

        helperCarries = false;
        if (Next == HuishanCraftStep.Store)
            Store();
        else
            StartStep();
    }

    private HuishanApprenticeActor ClosestHelper(Vector2 point)
    {
        HuishanApprenticeActor nearest = crew[0];
        for (int index = 1; index < crew.Count; index++)
        {
            if ((point - (Vector2)crew[index].transform.position).sqrMagnitude <
                (point - (Vector2)nearest.transform.position).sqrMagnitude)
                nearest = crew[index];
        }

        return nearest;
    }

    private void FinishStep()
    {
        string completed = HuishanWorkshopRoom.StepName(Next);
        var operatorSkills = OperatorSkills;
        var skillSystem = business.SkillSystem;
        if (Next == HuishanCraftStep.Paint)
            Quality = skillSystem.RollQuality(UnityEngine.Random.value, operatorSkills);

        // 本次时长和品质先按开工者计算，完成后才发给这个人的技艺经验。
        bool leveled = skillSystem.RecordStep(operatorSkills, Next);
        string performer = helper == null ? "你的" : helper.Profile.displayName + "的";
        string growth = leveled ? $" {performer}技艺升到 {skillSystem.Level(operatorSkills, HuishanSkill.Craft)} 级。" : string.Empty;
        Next++;
        ResetCarriers();
        ParkPiece();
        ShowNext();
        notice($"{completed}完成。{(Next == HuishanCraftStep.Store ? "拿起成品并送到入库台。" : "拿起工件，搬到下一道工位。")}{growth}");
    }

    private void Store()
    {
        var kind = Kind;
        var quality = Quality;
        DiscardSceneObject();
        Next = HuishanCraftStep.None;
        ResetCarriers();
        ShowNext();
        store(kind, quality);
    }

    private void ShowNext(float progress = 0f) =>
        room.ShowProgress(Next == HuishanCraftStep.None ? HuishanCraftStep.PrepareClay : Next, progress);
}
