using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
internal sealed class HuishanDaySaveData
{
    public int version;
    public int day;
    public bool morning;
    public bool opened;
    public int sold;
    public int revenue;
    public int stock;
    public int cash;
    public List<HuishanFigurineStack> warehouse;
    public int specialProgress;
}

internal sealed class HuishanStreetSaveFile
{
    public const int CurrentVersion = 3;

    private readonly string path;

    public HuishanStreetSaveFile(string path)
    {
        this.path = path;
    }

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
            message = "本地存档无法读取，本次从第 1 天开始。";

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

        // 旧版只有日结档。新版在早上进货后，也能恢复到原来的开张选择。
        if (data.version == 1 || data.version == 2)
        {
            data.morning = false;
            data.version = CurrentVersion;
        }

        return data.version == CurrentVersion
            && (!data.morning || (!data.opened && data.sold == 0 && data.revenue == 0))
            && data.specialProgress >= 0
            && data.specialProgress < HuishanWarehouse.CraftsPerSpecial
            && HuishanWarehouse.IsValidSnapshot(data.warehouse, data.stock);
    }
}
