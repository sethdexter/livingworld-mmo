using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking over the art kit without hands: every prop the game puts anywhere, in rows held up against the sky, and then houses as they stand. Only the picture run does this.
public partial class OnlineMain
{
    static readonly string[][] KitRows =
    {
        new[] { "table", "bench", "stool", "bed", "cupboard", "candle_table", "trunk_travel", "bookshelf", "writing_desk", "healer_cot", "straw_pallet" },
        new[] { "workbench", "sawhorse", "mason_bench", "butcher_block", "tailor_table", "cloth_shelf", "loom", "herb_rack", "apothecary_shelf", "mortar_table", "mannequin" },
        new[] { "tanning_frame", "tanning_vat", "brewing_vat", "bread_oven", "forge", "anvil", "meat_rack", "log_pile", "plank_stack", "block_stack", "stone_pile" },
        new[] { "well", "signpost", "lantern_post", "notice_board", "wanted_board", "hitching_post", "washing_line", "stocks", "wall_drystone", "gravestone", "grave_cross" },
        new[] { "hay_bale", "manger_hay", "stall_divider", "plough", "camp_tent", "boat_rowing", "bar_counter", "bar_run", "back_bar", "partition_plank", "partition_timber" },
        new[] { "door_plank", "stairs_plank_steep", "ladder_plank", "balcony_plank", "post_oak", "beam_oak", "brace_oak_knee", "wall_timber", "wall_timber_window_shuttered", "gable_timber", "wall_timber_door_porch" },
        new[] { "sign_boot", "sign_loaf", "sign_cup", "sign_key", "sign_shears", "sign_hammer", "sign_book", "sign_fish", "hanging_sign", "chimney_stone", "roof_ridge", "roof_ridge_thatch" },
    };

    async Task OverTheKit(Func<double, Task> wait, Func<string, Task> snap)
    {
        _hud.Visible = false; var here = Main.V(MyPoint); double noon = _frame!.Day / World.DaysPerYear * World.DaysPerYear * 24.0 + 45 * 24 + 12;
        async Task Shows(Vector3 at, string name, float dist, float pitch, float yaw) { _tour = at; _rig.Yaw = yaw; _rig.GoalDist = dist; _rig.Pitch = pitch; _poseSky = noon; _wet = 0; _land.Shown = 1; await wait(1.4); await snap(name); }
        var homes = _frame.Homes.Where(h => h.Place.At is var p && _frame.Homes.Count(o => Map.Distance(o.Place.At, p) < 25) >= 3).OrderBy(h => Map.Distance(h.Place.At, MyPoint)).Take(40).ToArray(); int n = 0;
        foreach (var h in _frame.Homes.Where(h => h.Livable && h.Design.Sign != Job.None).OrderBy(h => Map.Distance(h.Place.At, MyPoint)).Take(3).Concat(homes.Skip(14).Take(1)).Concat(homes.Skip(28).Take(1))) await Shows(Main.V(h.Place.At) + Vector3.Up * 2, $"{(char)('a' + n++)}-houses", 24, 27, (float)h.Place.Facing + Mathf.Pi / 2 + 0.6f);
        var kit = _houses.Kit; const float High = 45;
        for (int r = 0; r < KitRows.Length; r++)
        {
            var batches = KitRows[r].Where(kit.Has).Select(n => new KitBatch(_land, kit.Pieces[kit.PieceId(n)].Mesh, 8)).ToArray();
            for (int i = 0; i < batches.Length; i++) { batches[i].Put(new Transform3D(new Basis(Vector3.Up, r == 6 ? 1.15f : 0.45f), here + new Vector3(2.7f * (i % 6) - 6.7f, High - 2.9f * (i / 6), 0)), 3, 34, Kit.AllBuilt, 2); batches[i].Upload(); }
            await Shows(here + new Vector3(0, High - 2.6f, 0), $"{r + 1}-props", 13.5f, 14, 0); foreach (var b in batches) { b.Clear(); b.Upload(); }
        }
    }
}
