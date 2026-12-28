using System.Collections.Generic;

namespace RTSWorld.View
{
    // Unity Labs의 플립북(CC0) 표. tools/fetch_vfx.py가 받은 TGA를 assets/vfx/flipbooks에 둔다.
    // 파일 이름의 격자가 실제와 다른 것이 있어 그림을 재어 적었다. 온도만 담은 Flame02-temperature는 쓰지 않는다.
    public sealed class VfxCatalog
    {
        private readonly List<VfxSheetData> sheets = new List<VfxSheetData>();

        public VfxCatalog()
        {
            Add("Cloud01_8x8", 8, 8, 1.0f, true, false);
            Add("Cloud02_8x8", 8, 8, 1.0f, true, false);
            Add("Cloud03_8x8", 8, 8, 1.0f, true, false);
            Add("Cloud04_8x8", 8, 8, 1.0f, true, false);
            Add("DiscSmoke01_16x4", 16, 4, 0.5f, true, true);
            Add("CandleSmoke01_20x4", 20, 4, 0.4f, true, true);
            Add("WispySmoke01_8x8", 8, 8, 1.0f, true, false);
            Add("WispySmoke02_8x8", 8, 8, 1.0f, true, false);
            Add("WispySmoke03_8x8", 8, 8, 1.0f, true, false);
            Add("WispySmoke03b_8x8", 8, 8, 1.0f, true, false);
            Add("Explosion01-light-nofire_5x5", 5, 5, 1.0f, true, false);
            Add("Explosion01-nofire_5x5", 5, 5, 1.0f, true, false);
            Add("Explosion01_5x5", 5, 5, 1.0f, true, false);
            Add("Explosion01-light_5x5", 5, 5, 1.0f, true, false);
            Add("Explosion00_5x5", 5, 5, 1.0f, true, false);
            Add("Explosion02_5x5", 5, 5, 1.0f, true, false);
            Add("Explosion02HD_5x5", 5, 5, 1.0f, true, false);
            Add("Flame02_16x4", 16, 4, 0.5f, true, true);
            Add("Flame03_16x4", 16, 4, 0.5f, true, true);
            Add("Flame03-hollow_16x4", 16, 5, 0.625f, false, true);
            Add("SmallFlame01_16x4", 15, 4, 0.533f, true, true);
            Add("SmallFlame01-mini_16x4", 15, 4, 0.533f, true, true);
            Add("SmallFlame01-smaller_16x4", 15, 4, 0.533f, false, true);
            Add("FireBall01_8x8", 8, 8, 1.0f, false, false);
            Add("FireBall02_8x8", 8, 8, 1.0f, false, false);
            Add("FireBall03_8x8", 8, 8, 1.0f, false, false);
            Add("FireBall04_8x8", 8, 8, 1.0f, false, false);
        }

        public List<VfxSheetData> Sheets
        {
            get { return sheets; }
        }

        private void Add(string file, int columns, int rows, float aspect, bool hasAlpha, bool isRooted)
        {
            VfxSheetData sheet = new VfxSheetData();
            sheet.File = file;
            sheet.Columns = columns;
            sheet.Rows = rows;
            sheet.Aspect = aspect;
            sheet.HasAlpha = hasAlpha;
            sheet.IsRooted = isRooted;
            sheets.Add(sheet);
        }
    }
}
