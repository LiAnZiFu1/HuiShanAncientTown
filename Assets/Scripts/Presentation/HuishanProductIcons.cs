using System.Collections.Generic;
using UnityEngine;

// 16 格手绘图标。商城、仓库格子和大图共用同一张点采样精灵。
internal static class HuishanProductIcons
{
    private static readonly Dictionary<string, Sprite> cache = new();
    private static readonly Dictionary<char, Color32> palette = new()
    {
        ['#'] = new(58,45,43,255), ['b'] = new(135,73,48,255), ['o'] = new(215,135,59,255),
        ['y'] = new(255,204,83,255), ['w'] = new(255,245,208,255), ['r'] = new(196,65,43,255),
        ['g'] = new(41,107,98,255), ['m'] = new(116,183,147,255), ['s'] = new(169,181,177,255)
    };

    internal static Sprite Get(string id)
    {
        if (cache.TryGetValue(id, out var cached) && cached) return cached;
        string[] rows = id switch
        {
            "poster" => new[] {
                "..#.........#",".#############",".#oyyyyyyyyyo#","..#gggmmyygg#","..#gmwmmyygg#","..#m###mmmmm#","..#######mgm#","..#wrwrwwggg#","..#wwwwwwwww#","..#rrrrrrrrr#","..#ryyyryyyr#",".#############",".#ooooooooooo#",".#############"
            },
            "bus" => new[] {
                "..##########",".#ryyyyyyyyr#",".#rrrrrrrrrr#",".#mwwmmwmmwm#",".#mwmwmwmwmm#",".#gmmmgmmmgm#",".#gggggggggg#",".#rrrrrrrrrr#",".#wwrryyrrww#",".#yyrrrrrryy#",".#bb######bb#",".############","..###....###"
            },
            "wrap" => new[] {
                ".....#####","....#ww#ww#","....#w#.#w#","..###########",".#rwrrryrrrro#",".#rwrrryrrrro#",".#rrrrryrrrro#",".#rrrryyyrrro#",".#rrryywyyrro#",".#rrrryyyrrro#",".#rrrrryrrrro#",".#rrrrryrrrro#",".#bbbbbybbbbb#",".#############"
            },
            "box" => new[] {
                "...###...###","..#ryw#.#ryr#","..#rrr###rrr#","...###ryr###",".#############",".#wyyyrwryyyo#",".#oyyyrrryyyo#",".#############","..#oyyrrryyo#","..#oyyrrryyo#","..#oyyrrryyo#","..#byyrrryyb#","..#bbbrrrbbb#","..###########"
            },
            "roll" => new[] {
                "....########","...#wwwwwwww#","..#wswwwwwwss#","..#s#swwwws#s#","..#wswwwwwwss#","...##wwwwww##","....#wggggw#","....#wwwwww#","....#wbbwww#","...#wwwwwww#","..#wwggggw#",".#wwwwwww#",".#w#w#w##","..#.#.#"
            },
            "scanner" => new[] {
                "...#########","..#sssssssss#","..#gmmmmwmgg#","..#gmmwwmggg#","..#ggggggggg#","...#########",".....#ggg#","...#########","..#wsswsswsw#","..#wswsswsss#",".#wwwwwwwryys#",".#ggggggggggg#",".#g########gg#",".#############"
            },
            "tag" => new[] {
                "........####",".......#...#","...#######.#","..#yyyyyy##.",".#yyyyy#wy#",".#ryyyyyyy#","..#ryyggyy#","...#ryggyy#","....#rygy#",".....#ry#","......##"
            },
            "lamp" => new[] {
                ".#############",".#sssssssssss#",".#############","....#g#..#g#","..#####..#####",".#sggg#..#gggs#",".#gggg#..#gggg#",".#ywwy#..#ywwy#","..####....####","...yy......yy","..y..y....y..y",".y....y..y....y"
            },
            "color" => new[] {
                "...#########","..#oyyoyyoyy#","..#bbbbbbbbb#","...#########","..#wwmwwwwws#","..#wrrrrrrrb#","..#wroryrrrb#","..#wrryyyrrb#","..#wryyyyyyb#","..#wrrrrrrrb#","..#wrrrrrrrb#","..#bbbbbbbbb#","...#########"
            },
            "palette" => new[] {
                ".....#####","...##wwwww##","..#wwwrrwwww#",".#wywwrrwwggw#",".#yyywwwwwggw#",".#wwwwwwwwwww#",".#wggwwwwwwsw#",".#wggwww###sw#","..#wwwsw#.#s#","..#wwwwww###","...#sswwws#","....######"
            },
            "gold" => new[] {
                ".....#....y..","..y.#y#..yyy.","....###...y..","...#####....","...#oyo#..#.","...#bbb#.#y#","..#wwyww####",".#wwyywwyyyo#",".#wyyyyywyyo#",".#wywyyyyyyo#",".#oyyyyyyyoo#",".#ooyyyyyooo#","..#bbbbbbbb#","...########"
            },
            "brush" => new[] {
                "............##","...........#y#","..........#o#",".........#y#","........#o#",".......#b#","......#s#",".....#s#","....#gg#","...#sgg#","..#wsg#","..#rr#",".#rr#",".##"
            },
            "notes" => new[] {
                "...#########","...#wryyryrw#","...#wwwwwwws#","...#wggggwws#","...#wwwwrwws#","...#wgrrwwws#","...#wwrwwwws#","...#wggggws##","..#wwwwwwws#b#",".#rrrrrrrrrrb#",".#oyyyyyyyyob#","..###########"
            },
            "book" => new[] {
                "..##########",".#wwwwwwwwww#",".############",".#gmmmmmmggg#",".#gggggggggg#",".#gwggwwwwgg#",".#gsggwbwwgg#",".#gwggwwbwgg#",".#gsggwbbwgg#",".#gwggwwwwgg#",".#gggggggggg#",".#bbbbbbbbbb#",".############"
            },
            "flyer" => new[] {
                "....##########","....#rrrrrryr#","..###ryyryrrr#","..#w#rrrrryyr#",
                ".##s#wwwwwwww#",".#ws#w######w#",".#ws#wwwwwwww#",".#ws#wbbbbwww#",
                ".#ws#wwwwwwww#",".#ws#wgggww###",".#ws#wwwwww#y#",".#ws#########",
                ".#wsssssssss#",".###########" },
            "tea" => new[] {
                ".........yg....","..##########...","..#mmmggmgg#...",".############..",
                ".#gmmmmmmggg#..",".#gmwwwwwwgg#..",".#gmwwyywwgg#..",".#gmwyoyywgg#..",
                ".#gmwwygwwgg#..",".#gmwggwmwgg#..",".#gmwwwwwwgg#..",".#ggmmmmmggg#..",
                ".#oooooooooo#..",".############.." },
            "clay" => new[] {
                ".....######",".....#oyob#",".....######",".....#wmsm#","...##wwmmgs##",
                "..#wwmmmmmmgs#","..#wmgggggggs#","..#wwwwwwwwws#","..#wwwbooowws#",
                "..#wwbooyobws#","..#wwwwwwwwws#","..#mmgggggggg#","..#sggggggggs#",
                "...##########" },
            "sign" => new[] {
                ".......##","..###########","..#ooooyoooo#",".#############",
                ".#ryyyyyyyyyb#",".#rywwrwwrwyb#",".#rywrwwwrwyb#",".#rywwrwrwwyb#",
                ".#rywwrrrwwyb#",".#ryyyyyyyyyb#",".#############","...#ob#..#ob#",
                "...#bb#..#bb#","..#####..#####" },
            "case" => new[] {
                ".##############",".#boyyyyyyyyob#",".##############",".#b#wmwwmwww#b#",
                ".#o#mwwmwwmw#o#",".#o#wwmwwmww#o#",".#o#mmwwmwmw#o#",".#o#gggggggg#o#",
                ".#byyyyyyyyyyb#",".##############",".#boooobboooob#",".#boyoobbooyob#",
                ".##############","..###......###" },
            _ => new[] {
                ".........##","....##..#w#..#","...#w#..#s#.#y#","...#s#.#w#.#o#",
                "....#o##o#.#b#","..###o#bo##o##","..#oyyyyyyyyo#","..#bobobobobb#",
                "..#oooooooooo#","..#bggggggggb#","..#bggggggggb#","..#bobobobobb#",
                "..#oooooooooo#","...##########" }
        };
        var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            { name = "道具 · " + id, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[256];
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (palette.TryGetValue(rows[y][x], out var color)) pixels[(14-y)*16+x] = color;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return cache[id] = Sprite.Create(texture, new Rect(0,0,16,16), Vector2.one*.5f, 16, 0, SpriteMeshType.FullRect);
    }

    internal static void Release()
    {
        foreach (var sprite in cache.Values)
            if (sprite) { Object.Destroy(sprite.texture); Object.Destroy(sprite); }
        cache.Clear();
    }
}
