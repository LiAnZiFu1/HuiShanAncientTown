using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

internal enum HuishanSavePhase
{
    Settlement,
    Planning,
    Resting
}

[Serializable]
internal sealed class HuishanDaySaveData
{
    public int version;
    public int day;
    public bool morning;
    public int slot;
    public HuishanSavePhase phase;
    public bool opened;
    public int sold;
    public int revenue;
    public bool hasClosingSales;
    public int closingSold;
    public int closingRevenue;
    public int stock;
    public int cash;
    public List<HuishanFigurineStack> warehouse;
    public int specialProgress;
    public List<HuishanWorkRecord> work;
    public List<HuishanItemStack> supplies;
    // 旧存档缺省为 None。进度只记录下一道工序，在工位上的计时不写进存档。
    public HuishanCraftStep workshopStep;
    public FigurineKind workshopKind;
    public FigurineQuality workshopQuality;
    // 旧版经验字段只用于迁移。
    public int saleExperience;
    public int craftExperience;
    public HuishanCharacterSkills playerSkills;
    public HuishanStaffState staff;
    public HuishanStoryProgress story;
}

internal sealed class HuishanStreetSaveFile
{
    public const int CurrentVersion = 6;

    private readonly string path;

    public HuishanStreetSaveFile(string path)
    {
        this.path = path;
    }

    // 即使两份存档都无法解析，覆盖前也要征得玩家确认。
    public bool HasFiles => File.Exists(path) || File.Exists(path + ".bak");

    public HuishanDaySaveData Load(out string message)
    {
        message = string.Empty;
        if (TryRead(path, out HuishanDaySaveData data))
            return data;

        // 主档损坏或缺失时，尝试使用上一份备份。
        string backup = path + ".bak";
        if (TryRead(backup, out data))
        {
            message = "已从上一份备份恢复。";
            return data;
        }

        if (File.Exists(path) || File.Exists(backup))
            message = "本地存档和备份均无法读取。";

        return null;
    }

    public bool TrySave(HuishanDaySaveData data, out string error)
    {
        try
        {
            // 先完整写好同目录的临时文件，再替换主档，避免把主档写到一半。
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string pending = path + ".tmp";
            File.WriteAllText(pending, JsonUtility.ToJson(data, true));
            if (File.Exists(path))
            {
                // 如果本次从备份恢复，替换损坏的主档时保留有效的旧备份。
                string backup = TryRead(path, out _) ? path + ".bak" : null;
                File.Replace(pending, path, backup);
            }
            else
            {
                File.Move(pending, path);
            }

            error = string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            error = exception.Message;
            return false;
        }
    }

    private static bool TryRead(string candidate, out HuishanDaySaveData data)
    {
        data = null;
        if (!File.Exists(candidate))
            return false;

        try
        {
            data = JsonUtility.FromJson<HuishanDaySaveData>(File.ReadAllText(candidate));
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
        {
            return false;
        }

        if (data == null || data.day <= 0 || data.cash < 0 || data.stock < 0 || data.sold < 0 || data.revenue < 0)
            return false;

        if (data.version == 1)
        {
            // 老版只记录大阿福总数，读档时归入「普通大阿福」仓格。
            data.warehouse = new List<HuishanFigurineStack>();
            if (data.stock > 0)
                data.warehouse.Add(new HuishanFigurineStack { kind = FigurineKind.Afu, quality = FigurineQuality.Common, count = data.stock });

            data.specialProgress = 0;
        }

        // 旧日结对应新版夜晚结束。第三版的早间进货档对应新一天的上午选择。
        if (data.version >= 1 && data.version <= 3)
        {
            bool wasMorning = data.version == 3 && data.morning;
            data.slot = wasMorning ? 0 : HuishanStreetDay.LastSlot;
            data.phase = wasMorning ? HuishanSavePhase.Planning : HuishanSavePhase.Settlement;
            data.version = 4;
        }

        if (data.version == 4)
        {
            // 制作经验迁入技艺，销售经验迁入口才。旧档里学徒首次获得配置中的初始等级。
            data.playerSkills = new HuishanCharacterSkills
            {
                craftExperience = data.craftExperience,
                speechExperience = data.saleExperience
            };
            if (data.staff?.hired != null)
            {
                foreach (HuishanApprenticeRecord apprentice in data.staff.hired)
                {
                    if (apprentice != null)
                        apprentice.skills = null;
                }
            }
            data.version = 5;
        }

        if (data.version == 5)
        {
            // 沿用旧档已完成的步骤与彩绘品质，不额外生成或出售泥人。
            data.work = new List<HuishanWorkRecord>();
            if (data.workshopStep != HuishanCraftStep.None)
                data.work.Add(new HuishanWorkRecord { next = data.workshopStep, kind = data.workshopKind, quality = data.workshopQuality });
            data.supplies = new List<HuishanItemStack>();
            data.version = CurrentVersion;
        }

        return data.version == CurrentVersion
            && (uint)data.slot <= HuishanStreetDay.LastSlot && (uint)data.phase <= (uint)HuishanSavePhase.Resting
            && (data.phase != HuishanSavePhase.Settlement || data.slot == HuishanStreetDay.LastSlot)
            && (!data.hasClosingSales || (data.phase == HuishanSavePhase.Settlement
                && data.closingSold >= 0 && data.closingSold <= data.sold
                && data.closingRevenue >= 0 && data.closingRevenue <= data.revenue))
            && data.work != null && data.work.TrueForAll(record => record != null && record.Valid)
            && HuishanSupplies.Valid(data.supplies)
            && HuishanCharacterSkills.IsValid(data.playerSkills)
            && HuishanBusiness.IsValidStaff(data.staff)
            && HuishanStoryProgress.IsValid(data.story)
            && data.specialProgress >= 0
            && data.specialProgress < HuishanWarehouse.CraftsPerSpecial
            && HuishanWarehouse.IsValidSnapshot(data.warehouse, data.stock);
    }
}
