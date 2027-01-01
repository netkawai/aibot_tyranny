#requires -Version 5.1
<#
    Passability.psm1 — screenshot passability pattern classifier for
    Pillars of Eternity / Tyranny (PowerShell 5.1 + C# via Add-Type).

    Categorizes screenshot cells into walkable / blocked / unknown from
    graphical patterns learned from Pillars of Eternity scenes:
      - walkable: stone/cobblestone/flagstone floor, wooden planks, dirt/grass
      - blocked:  black void/out-of-bounds, walls/cliffs/rubble, water, bright
                  fire/magic, high-clutter props/furniture, UI/dialogue panels
    When the Tyranny bridge is available, the classifier is compared against
    the game's own navmesh ground truth (bridge `walkgrid`).
#>

if (-not ('GameBotPass.Analyzer' -as [type])) {
    Add-Type -AssemblyName System.Drawing
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace GameBotPass
{
    public class Cell
    {
        public int X, Y;
        public int Label; // 1 walkable, 0 blocked, 2 unknown
        public double Lum, Sat, Edge, Dark, Water, Bright, Warm, Green, Std;
        public bool Bridge;
        public bool Ui;
    }

    public class Result
    {
        public int Width, Height, Step;
        public List<Cell> Cells = new List<Cell>();
        public int TP, FP, FN, TN;
        public double Precision, Recall, F1, Agreement;
        public List<string> Targets = new List<string>();
    }

    public static class Analyzer
    {
        static bool IsUi(int x, int y, int w, int h, string game)
        {
            if (game == "tyranny")
            {
                if (y < 56 && x > 470 && x < 900) return true;      // top location banner
                if (x < 92 && y > 312) return true;                // bottom-left portraits/action bar
                if (x > 945 && y > 600) return true;               // bottom-right minimap
                if (x > 1330 && y > 420 && y < 615) return true;   // right-side buttons
            }
            else
            {
                if (y > 630) return true;                          // PoE bottom action bar + log
                if (y < 58) return true;                           // PoE top portraits in some captures
            }
            return false;
        }

        static double Hue(int r, int g, int b)
        {
            double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
            double max = Math.Max(rf, Math.Max(gf, bf));
            double min = Math.Min(rf, Math.Min(gf, bf));
            double d = max - min;
            if (d < 1e-6) return 0;
            double h;
            if (max == rf) h = ((gf - bf) / d) % 6;
            else if (max == gf) h = (bf - rf) / d + 2;
            else h = (rf - gf) / d + 4;
            h *= 60;
            if (h < 0) h += 360;
            return h;
        }

        public static Result Analyze(string imagePath, string outPath, int step, string game, string[] bridgeCells, int partyX, int partyY)
        {
            if (step < 8) step = 8;
            Result res = new Result();
            HashSet<string> bridge = new HashSet<string>();
            bool hasBridge = bridgeCells != null && bridgeCells.Length > 0;
            if (hasBridge)
            {
                foreach (string s in bridgeCells)
                {
                    if (string.IsNullOrEmpty(s)) continue;
                    string[] p = s.Split(',');
                    if (p.Length == 2) bridge.Add(p[0] + "," + p[1]);
                }
            }

            using (Bitmap src = new Bitmap(imagePath))
            {
                int w = src.Width, h = src.Height;
                res.Width = w; res.Height = h; res.Step = step;
                BitmapData bd = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                int stride = bd.Stride;
                byte[] data = new byte[stride * h];
                Marshal.Copy(bd.Scan0, data, 0, data.Length);
                src.UnlockBits(bd);

                // luminance array for edge detection
                double[] lum = new double[w * h];
                for (int y = 0; y < h; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        int i = row + x * 3;
                        byte b = data[i], g = data[i + 1], r = data[i + 2];
                        lum[y * w + x] = 0.299 * r + 0.587 * g + 0.114 * b;
                    }
                }

                for (int cy = 0; cy + step <= h; cy += step)
                {
                    for (int cx = 0; cx + step <= w; cx += step)
                    {
                        int n = 0, uiN = 0;
                        double sumR = 0, sumG = 0, sumB = 0, sumLum = 0, sumSat = 0;
                        double dark = 0, water = 0, bright = 0, warm = 0, green = 0, edge = 0;
                        double sumLum2 = 0;
                        for (int y = cy; y < cy + step; y++)
                        {
                            for (int x = cx; x < cx + step; x++)
                            {
                                if (IsUi(x, y, w, h, game)) { uiN++; continue; }
                                int i = y * stride + x * 3;
                                int b = data[i], g = data[i + 1], r = data[i + 2];
                                double rf = r, gf = g, bf = b;
                                double l = 0.299 * rf + 0.587 * gf + 0.114 * bf;
                                double max = Math.Max(rf, Math.Max(gf, bf));
                                double min = Math.Min(rf, Math.Min(gf, bf));
                                double sat = max > 0 ? (max - min) / max : 0;
                                double hue = Hue(r, g, b);
                                n++;
                                sumR += rf; sumG += gf; sumB += bf; sumLum += l; sumSat += sat;
                                sumLum2 += l * l;
                                if (l < 22) dark++;
                                if (l > 212 && sat > 0.42) bright++;
                                // water: blue/cyan dominant, moderately bright, saturated
                                if (bf > rf * 1.25 && bf > gf * 1.08 && sat > 0.30 && l > 55) water++;
                                if (hue >= 20 && hue <= 60 && sat > 0.33 && l > 45) warm++;
                                if (hue >= 75 && hue <= 165 && sat > 0.24 && l > 35) green++;
                                // sobel on luminance (clamped)
                                int xm = x > 0 ? x - 1 : x, xp = x < w - 1 ? x + 1 : x;
                                int ym = y > 0 ? y - 1 : y, yp = y < h - 1 ? y + 1 : y;
                                double gx = lum[y * w + xp] - lum[y * w + xm];
                                double gy = lum[yp * w + x] - lum[ym * w + x];
                                edge += Math.Sqrt(gx * gx + gy * gy);
                            }
                        }
                        if (n == 0) continue;
                        Cell c = new Cell();
                        c.X = cx; c.Y = cy; c.Ui = uiN > n * 0.5;
                        c.Lum = sumLum / n;
                        c.Sat = sumSat / n;
                        c.Std = Math.Sqrt(Math.Max(0, sumLum2 / n - c.Lum * c.Lum));
                        c.Edge = edge / n;
                        c.Dark = (double)dark / n;
                        c.Water = (double)water / n;
                        c.Bright = (double)bright / n;
                        c.Warm = (double)warm / n;
                        c.Green = (double)green / n;

                        // --- graphical passability rules (calibrated on PoE scenes) ---
                        int label = 2;
                        if (c.Ui) label = 0;
                        else if (c.Dark > 0.80 && c.Lum < 18) label = 0;           // black void / unexplored
                        else if (c.Water > 0.42) label = 0;                        // water
                        else if (c.Bright > 0.16) label = 0;                       // fire / magic glow
                        else if (c.Edge > 55 && (c.Sat > 0.50 || c.Warm > 0.35 || c.Std > 45)) label = 0; // clutter/props/rock
                        else if (c.Edge < 48 && c.Std < 48 && c.Water < 0.35 && c.Dark < 0.88 && c.Lum > 10) label = 1; // stone/wood/dirt/grass/dark ground
                        else if (c.Edge > 45 && c.Dark > 0.35) label = 0;
                        else label = 2;
                        c.Label = label;
                        string key = (cx + step / 2).ToString() + "," + (cy + step / 2).ToString();
                        c.Bridge = hasBridge && !c.Ui && bridge.Contains(key);
                        if (hasBridge && !c.Ui)
                        {
                            bool predictedWalk = label == 1;
                            if (predictedWalk && c.Bridge) res.TP++;
                            else if (predictedWalk && !c.Bridge) res.FP++;
                            else if (!predictedWalk && c.Bridge) res.FN++;
                            else res.TN++;
                        }
                        res.Cells.Add(c);
                    }
                }

                if (hasBridge)
                {
                    double prec = (res.TP + res.FP) > 0 ? (double)res.TP / (res.TP + res.FP) : 0;
                    double rec = (res.TP + res.FN) > 0 ? (double)res.TP / (res.TP + res.FN) : 0;
                    res.Precision = prec;
                    res.Recall = rec;
                    res.F1 = (prec + rec) > 0 ? 2 * prec * rec / (prec + rec) : 0;
                    res.Agreement = (double)(res.TP + res.TN) / Math.Max(1, res.TP + res.TN + res.FP + res.FN);
                }

                // --- candidate click targets (safe walkable cells away from obstacles/UI) ---
                HashSet<string> walkSet = new HashSet<string>();
                foreach (Cell c in res.Cells)
                {
                    if (c.Ui) continue;
                    bool walk = hasBridge ? c.Bridge : (c.Label == 1);
                    if (walk) walkSet.Add(c.X + "," + c.Y);
                }
                // simple distance-from-nonwalkable erosion: require 4 neighbors walkable
                List<Cell> safe = new List<Cell>();
                foreach (Cell c in res.Cells)
                {
                    if (!walkSet.Contains(c.X + "," + c.Y)) continue;
                    bool ok = true;
                    int[] dx = new int[] { -step, step, 0, 0 };
                    int[] dy = new int[] { 0, 0, -step, step };
                    for (int k = 0; k < 4; k++)
                    {
                        if (!walkSet.Contains((c.X + dx[k]) + "," + (c.Y + dy[k]))) { ok = false; break; }
                    }
                    if (ok) safe.Add(c);
                }
                List<Cell> pool = safe.Count > 0 ? safe : res.Cells;
                List<Cell> candidates = new List<Cell>();
                foreach (Cell c in pool)
                {
                    bool walk = hasBridge ? c.Bridge : (c.Label == 1);
                    if (!walk) continue;
                    double dx = (c.X + step * 0.5) - partyX;
                    double dy = (c.Y + step * 0.5) - partyY;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < 90 || d > 520) continue;
                    candidates.Add(c);
                }
                candidates.Sort(delegate(Cell a, Cell b)
                {
                    double da = Math.Abs(((a.X + step * 0.5) - partyX) + ((a.Y + step * 0.5) - partyY) * 0.15);
                    double db = Math.Abs(((b.X + step * 0.5) - partyX) + ((b.Y + step * 0.5) - partyY) * 0.15);
                    return db.CompareTo(da);
                });
                int added = 0;
                for (int i = 0; i < candidates.Count && added < 8; i++)
                {
                    Cell c = candidates[i];
                    int tx = c.X + step / 2, ty = c.Y + step / 2;
                    bool farEnough = true;
                    foreach (string s in res.Targets)
                    {
                        string[] p = s.Split(',');
                        int px = int.Parse(p[0]), py = int.Parse(p[1]);
                        if (Math.Abs(px - tx) < 90 && Math.Abs(py - ty) < 90) { farEnough = false; break; }
                    }
                    if (!farEnough) continue;
                    res.Targets.Add(tx + "," + ty);
                    added++;
                }

                // --- write annotated overlay ---
                if (!string.IsNullOrEmpty(outPath))
                {
                    using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.DrawImage(src, 0, 0, w, h);
                        using (SolidBrush walkBrush = new SolidBrush(Color.FromArgb(90, 0, 220, 60)))
                        using (SolidBrush blockBrush = new SolidBrush(Color.FromArgb(90, 230, 40, 40)))
                        using (SolidBrush unknownBrush = new SolidBrush(Color.FromArgb(45, 240, 220, 40)))
                        using (SolidBrush uiBrush = new SolidBrush(Color.FromArgb(60, 120, 120, 120)))
                        using (Pen fpPen = new Pen(Color.FromArgb(230, 255, 220, 0), 2))
                        using (Pen fnPen = new Pen(Color.FromArgb(230, 0, 160, 255), 2))
                        using (Pen gridPen = new Pen(Color.FromArgb(40, 255, 255, 255), 1))
                        using (Pen targetPen = new Pen(Color.FromArgb(240, 255, 0, 255), 2))
                        {
                            foreach (Cell c in res.Cells)
                            {
                                if (c.Ui) { g.FillRectangle(uiBrush, c.X, c.Y, step, step); continue; }
                                if (c.Label == 1) g.FillRectangle(walkBrush, c.X, c.Y, step, step);
                                else if (c.Label == 0) g.FillRectangle(blockBrush, c.X, c.Y, step, step);
                                else g.FillRectangle(unknownBrush, c.X, c.Y, step, step);
                                if (hasBridge)
                                {
                                    if (c.Label == 1 && !c.Bridge) g.DrawRectangle(fpPen, c.X + 1, c.Y + 1, step - 2, step - 2);
                                    else if (c.Label != 1 && c.Bridge) g.DrawRectangle(fnPen, c.X + 1, c.Y + 1, step - 2, step - 2);
                                }
                            }
                            for (int x = 0; x < w; x += step) g.DrawLine(gridPen, x, 0, x, h);
                            for (int y = 0; y < h; y += step) g.DrawLine(gridPen, 0, y, w, y);
                            using (SolidBrush tp = new SolidBrush(Color.FromArgb(255, 255, 0, 255)))
                            using (Font f = new Font("Consolas", 9, FontStyle.Bold))
                            {
                                int idx = 1;
                                foreach (string s in res.Targets)
                                {
                                    string[] p = s.Split(',');
                                    int tx = int.Parse(p[0]), ty = int.Parse(p[1]);
                                    g.FillEllipse(tp, tx - 5, ty - 5, 10, 10);
                                    g.DrawString(idx.ToString(), f, tp, tx + 7, ty - 7);
                                    idx++;
                                }
                            }
                            using (Pen partyPen = new Pen(Color.FromArgb(255, 255, 255, 255), 2))
                            {
                                g.DrawEllipse(partyPen, partyX - 14, partyY - 14, 28, 28);
                                g.DrawLine(partyPen, partyX - 20, partyY, partyX + 20, partyY);
                                g.DrawLine(partyPen, partyX, partyY - 20, partyX, partyY + 20);
                            }
                        }
                        string dir = System.IO.Path.GetDirectoryName(outPath);
                        if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                        bmp.Save(outPath, ImageFormat.Png);
                    }
                }
            }
            return res;
        }
    }
}
'@
}

function Invoke-PassabilityAnalysis {
    <#
    .SYNOPSIS
        Runs the screenshot passability classifier and optionally compares with
        the live Tyranny bridge `walkgrid` ground truth.
    #>
    param(
        [Parameter(Mandatory)][string]$Image,
        [string]$Out,
        [int]$Step = 24,
        [ValidateSet('tyranny', 'poe')][string]$Game = 'tyranny',
        [string[]]$BridgeCells = @(),
        [int]$PartyX = 683,
        [int]$PartyY = 384,
        [switch]$UseBridge,
        [int]$BridgeStep = 24
    )
    $full = (Resolve-Path $Image).Path
    if ($UseBridge) {
        $wg = Invoke-GBBridge -Command ("walkgrid " + $BridgeStep)
        if (-not $wg.ok) { throw "bridge walkgrid failed: $($wg.error)" }
        $Step = $BridgeStep
        $BridgeCells = @($wg.cells | ForEach-Object { "$($_.x),$($_.y)" })
    }
    $res = [GameBotPass.Analyzer]::Analyze($full, $Out, $Step, $Game, [string[]]$BridgeCells, $PartyX, $PartyY)
    [pscustomobject]@{
        Image      = $full
        Out        = $Out
        Width      = $res.Width
        Height     = $res.Height
        Step       = $res.Step
        Cells      = $res.Cells.Count
        Walkable   = @($res.Cells | Where-Object { $_.Label -eq 1 }).Count
        Blocked    = @($res.Cells | Where-Object { $_.Label -eq 0 }).Count
        Unknown    = @($res.Cells | Where-Object { $_.Label -eq 2 }).Count
        BridgeMode = $UseBridge
        TP         = $res.TP
        FP         = $res.FP
        FN         = $res.FN
        TN         = $res.TN
        Precision  = [math]::Round($res.Precision, 3)
        Recall     = [math]::Round($res.Recall, 3)
        F1         = [math]::Round($res.F1, 3)
        Agreement  = [math]::Round($res.Agreement, 3)
        Targets    = $res.Targets
    }
}

Export-ModuleMember -Function *-Passability*
