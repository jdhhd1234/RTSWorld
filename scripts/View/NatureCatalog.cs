using System.Collections.Generic;

namespace RTSWorld.View
{
    // Poly Haven의 pine_forest, verdant_trail 묶음(CC0)에서 어떤 모델을 어디에 쓰는지 적은 표.
    public sealed class NatureCatalog
    {
        private readonly List<NatureModel> models = new List<NatureModel>();

        public NatureCatalog()
        {
            Add(NatureGroup.Conifer, "fir_tree_01", "abc", 1.0f, 2500);
            Add(NatureGroup.Conifer, "pine_tree_01", "abc", 1.0f, 2500);
            Add(NatureGroup.Conifer, "fir_sapling_medium", "abc", 1.2f, 2500);
            Add(NatureGroup.Conifer, "pine_sapling_medium", "abc", 1.1f, 2500);
            Add(NatureGroup.Broadleaf, "jacaranda_tree", "a", 0.75f, 5000);
            Add(NatureGroup.Broadleaf, "island_tree_01", "a", 2.0f, 5000);
            Add(NatureGroup.Broadleaf, "tree_small_02", "a", 2.0f, 5000);

            Add(NatureGroup.Sapling, "fir_sapling", "abc", 1.8f, 3000);
            Add(NatureGroup.Sapling, "pine_sapling_small", "abc", 1.8f, 3000);
            Add(NatureGroup.Shrub, "shrub_01", "a", 1.2f, 5000);
            Add(NatureGroup.Shrub, "shrub_02", "abcd", 1.6f, 5000);
            Add(NatureGroup.Shrub, "shrub_03", "a", 1.2f, 5000);
            Add(NatureGroup.Shrub, "shrub_04", "a", 1.2f, 5000);
            Add(NatureGroup.Fern, "fern_02", "a", 1.1f, 20000);
            Add(NatureGroup.Grass, "grass_medium_01", "a", 1.2f, 20000, 2.4f);
            Add(NatureGroup.Grass, "grass_medium_02", "a", 1.2f, 20000, 1.2f);
            Add(NatureGroup.Moss, "moss_01", "a", 0.8f, 8000);

            Add(NatureGroup.Stone, "rock_07", "a", 1.0f, 2500);
            Add(NatureGroup.Stone, "rock_09", "a", 1.0f, 2500);
            Add(NatureGroup.Stone, "stone_01", "a", 1.0f, 2500);
            Add(NatureGroup.Stone, "sand_rocks_small_01", "a", 0.8f, 2500);
            Add(NatureGroup.Boulder, "boulder_01", "a", 1.3f, 2000);
            Add(NatureGroup.Boulder, "coast_rocks_05", "a", 1.0f, 2000);
            Add(NatureGroup.Boulder, "rock_moss_set_01", "123456", 1.0f, 2000);
            Add(NatureGroup.Boulder, "rock_moss_set_02", "7,8,9,10,11,12,13", 1.0f, 2000);
            Add(NatureGroup.Log, "dead_tree_trunk", "a", 1.6f, 2000);
            Add(NatureGroup.Log, "dead_tree_trunk_02", "a", 1.2f, 2000);
            Add(NatureGroup.Root, "tree_stump_01", "a", 1.0f, 2000);
            Add(NatureGroup.Root, "tree_stump_02", "a", 1.0f, 2000);
            Add(NatureGroup.Root, "pine_roots", "ab", 1.2f, 2000);
            Add(NatureGroup.Root, "root_cluster_01", "a", 0.8f, 2000);
            Add(NatureGroup.Root, "root_cluster_02", "a", 1.2f, 2000);
            Add(NatureGroup.Root, "single_root", "a", 1.2f, 2000);
            Add(NatureGroup.Litter, "dry_branches_medium_01", "a", 1.2f, 3000);

            // nature_planner.hpp의 OUTCROP_RADII와 순서가 같아야 한다.
            Add(NatureGroup.Outcrop, "coastal_cliff_02", "a", 1.0f, 60);
            Add(NatureGroup.Outcrop, "coastal_cliff_04", "a", 1.0f, 60);
            Add(NatureGroup.Outcrop, "mountainside", "a", 1.0f, 60);
            Add(NatureGroup.Outcrop, "rock_face_01", "a", 1.0f, 60);
            Add(NatureGroup.Outcrop, "rock_face_02", "a", 1.0f, 60);
        }

        public List<NatureModel> Models
        {
            get { return models; }
        }

        // variants는 한 글자씩이거나 쉼표로 나눈 이름이다.
        private void Add(NatureGroup group, string file, string variants, float scale, int capacity, float brightness = 1.7f)
        {
            NatureModel model = new NatureModel();
            model.Group = group;
            model.File = file;
            model.Variants = variants.Split(',');
            if (!variants.Contains(','))
            {
                model.Variants = new string[variants.Length];
                for (int i = 0; i < variants.Length; i++)
                {
                    model.Variants[i] = variants[i].ToString();
                }
            }
            model.Scale = scale;
            model.Capacity = capacity;
            model.Brightness = brightness;
            models.Add(model);
        }
    }
}
