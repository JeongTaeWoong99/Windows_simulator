using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameData;
using MikaProtocol;
using UnityEditor;
using UnityEngine;

namespace DesktopWindowControl.EditorTools
{
    // 결과물과 목록('VisualCatalog')이 규격을 지키는지 본다. 고치지 않고 알리기만 한다.
    //   ❌ 오류 — 화면이 깨진다 (빈 프레임 · 칸 크기 다름 · 대체 그림 없음)
    //   ⚠️ 경고 — 보기에 어긋난다 (배경 이음매)
    //   ℹ️ 알림 — 대체 그림으로 버티는 중 (그림 없는 캐릭터·산업)
    internal static class ArtValidator
    {
        // 배경 양 끝 열의 차이가 안쪽 이웃 열 차이 평균의 몇 배를 넘으면 이음매로 보나
        private const float SeamRatio = 3f;

        // 이음매 판정의 바닥값 — 거의 단색인 층에서 비율만 커지는 것을 거른다 (채널 평균 차)
        private const float SeamFloor = 6f;

        private static readonly EIndustryType[] Industries =
        {
            EIndustryType.Farming, EIndustryType.Excavation, EIndustryType.Mining, EIndustryType.Logging, EIndustryType.Hunting,
        };

        [MenuItem(ArtSpec.MenuRoot + "검사", priority = 1)]
        public static void ValidateFromMenu()
        {
            string report = Validate();
            Debug.Log($"[아트] 검사\n{report}");
        }

        public static string Validate()
        {
            var report = new StringBuilder();

            foreach (CharacterVisual visual in FindAll<CharacterVisual>())
            {
                CheckCharacter(visual, report);
            }

            foreach (BackgroundVisual visual in FindAll<BackgroundVisual>())
            {
                CheckBackground(visual, report);
            }

            foreach (TargetVisual visual in FindAll<TargetVisual>())
            {
                if (visual.Sprite == null || visual.Flash == null)
                {
                    report.AppendLine($"❌ 대상 {visual.name}: 그림 또는 섬광이 비어 있다");
                }
            }

            CheckCatalog(report);
            CheckResolution(report);
            CheckIconNames(report);
            CheckSounds(report);

            return report.Length > 0 ? report.ToString() : "✅ 문제 없음";
        }

        // 배경 층의 왼쪽 끝과 오른쪽 끝이 이어지는가. 이어지면 null
        public static string? CheckSeam(ArtImage layer)
        {
            float edge     = ColumnDiff(layer, layer.Width - 1, 0);
            float interior = 0f;

            for (int x = 0; x < layer.Width - 1; x++)
            {
                interior += ColumnDiff(layer, x, x + 1);
            }

            interior /= layer.Width - 1;

            return edge > SeamFloor && edge > interior * SeamRatio
                ? $"양 끝이 이어지지 않는다 (끝 차이 {edge:0.0} · 안쪽 평균 {interior:0.0})"
                : null;
        }

        private static float ColumnDiff(ArtImage image, int a, int b)
        {
            float sum = 0f;

            for (int y = 0; y < image.Height; y++)
            {
                Color32 ca = image[a, y];
                Color32 cb = image[b, y];
                sum += (Math.Abs(ca.r - cb.r) + Math.Abs(ca.g - cb.g) + Math.Abs(ca.b - cb.b) + Math.Abs(ca.a - cb.a)) / 4f;
            }

            return sum / image.Height;
        }

        private static void CheckCharacter(CharacterVisual visual, StringBuilder report)
        {
            if (visual.RunFrames.Length == 0 || visual.Attacks.Length == 0 || visual.Attacks.Any(a => a.frames == null || a.frames.Length == 0))
            {
                report.AppendLine($"❌ 캐릭터 {visual.name}: 달리기·공격 프레임이 비어 있다");
                return;
            }

            // 칸은 캐릭터마다 다를 수 있다 — 레시피의 'cellSize'
            CharacterRecipe? recipe = ArtBaker.FindRecipe(visual);
            Vector2Int       cell   = recipe != null ? recipe.CellSize : ArtSpec.CharacterCell;

            foreach (Sprite? frame in visual.IdleFrames.Concat(visual.RunFrames).Concat(visual.Attacks.SelectMany(a => a.frames.Concat(a.effectFrames ?? System.Array.Empty<Sprite>()))))
            {
                if (frame == null || (int)frame.rect.width != cell.x || (int)frame.rect.height != cell.y)
                {
                    report.AppendLine($"❌ 캐릭터 {visual.name}: 프레임이 비었거나 칸({cell.x}×{cell.y})과 크기가 다르다 — {frame?.name}");
                    return;
                }
            }

            for (int i = 0; i < visual.Attacks.Length; i++)
            {
                CharacterVisual.AttackMotion motion = visual.Attacks[i];

                if (motion.hitFrame < 0 || motion.hitFrame >= motion.frames.Length)
                {
                    report.AppendLine($"❌ 캐릭터 {visual.name}: {i + 1}타의 타격 프레임 {motion.hitFrame}이 공격 범위 밖이다");
                }
            }

            if (visual.Portrait == null || visual.Head == null)
            {
                report.AppendLine($"⚠️ 캐릭터 {visual.name}: 상반신·머리 크롭이 비어 있다");
            }
        }

        private static void CheckBackground(BackgroundVisual visual, StringBuilder report)
        {
            if (visual.Layers.Length == 0)
            {
                report.AppendLine($"❌ 배경 {visual.name}: 층이 없다");
                return;
            }

            // 무대 높이는 사람이 SO에서 다듬는 값이라 그림 높이와 달라도 된다(층을 그 높이로 늘려 그린다).
            // 층끼리 높이가 다르면 층마다 다른 비율로 늘어나 어긋난다 — 그것만 잡는다.
            int artHeight = visual.Layers.Select(layer => layer.texture).FirstOrDefault(t => t != null)?.height ?? 0;

            for (int i = 0; i < visual.Layers.Length; i++)
            {
                Texture2D texture = visual.Layers[i].texture;

                if (texture == null)
                {
                    report.AppendLine($"❌ 배경 {visual.name}: L{i}이 비었다");
                    continue;
                }

                if (texture.height != artHeight)
                {
                    report.AppendLine($"❌ 배경 {visual.name}: L{i}의 높이 {texture.height}이 다른 층({artHeight})과 다르다");
                }

                if (texture.wrapModeU != TextureWrapMode.Repeat)
                {
                    report.AppendLine($"❌ 배경 {visual.name}: L{i}이 가로 반복(Repeat)이 아니다");
                }

                string? seam = CheckSeam(ArtImage.FromTexture(texture));
                if (seam != null)
                {
                    report.AppendLine($"⚠️ 배경 {visual.name}: L{i} {seam}");
                }
            }

            if (!visual.Layers.Any(layer => Mathf.Approximately(layer.speedRatio, 1f)))
            {
                report.AppendLine($"⚠️ 배경 {visual.name}: 속도 1.0인 땅 층이 없다 — 대상이 땅 위에서 미끄러져 보인다");
            }

            if (visual.GroundHeight <= 0 || visual.GroundHeight >= visual.StageHeight)
            {
                report.AppendLine($"⚠️ 배경 {visual.name}: 땅 높이 {visual.GroundHeight}이 무대 안에 있지 않다");
            }

            if (artHeight > 0 && visual.StageHeight != artHeight)
            {
                report.AppendLine($"ℹ️ 배경 {visual.name}: 무대 높이를 다듬었다 — 그림 {artHeight} → {visual.StageHeight} (세로 ×{(float)visual.StageHeight / artHeight:0.##})");
            }

            ArtImage.ClearCache();
        }

        private static void CheckCatalog(StringBuilder report)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<VisualCatalog>(ArtSpec.CatalogPath);

            if (catalog == null)
            {
                report.AppendLine($"❌ 목록이 없다 — {ArtSpec.CatalogPath}");
                return;
            }

            // 없는 TID로 찾으면 대체 그림이 나온다
            if (catalog.GetCharacter(int.MinValue) == null)
            {
                report.AppendLine("❌ 목록: 대체 캐릭터(1번)가 비어 있다");
            }

            if (catalog.GetBackground(EIndustryType.None) == null)
            {
                report.AppendLine("❌ 목록: 기본 배경이 비어 있다");
            }

            foreach (EIndustryType industry in Industries)
            {
                if (catalog.GetTarget(industry) == null)
                {
                    report.AppendLine($"ℹ️ 목록: {industry} 대상이 없다 — 대상 없이 달리기만 한다");
                }
            }

            GameDataLoader.Load();

            var missing = new List<string>();
            foreach (CharacterTableRow row in GameTable.CharacterTable.All)
            {
                if (!catalog.HasCharacter(row.CharacterTID))
                {
                    missing.Add($"{row.CharacterTID} {row.Name}");
                }
            }

            if (missing.Count > 0)
            {
                report.AppendLine($"ℹ️ 목록: 그림 없는 캐릭터 {missing.Count}종 — 대체 그림으로 그린다\n   {string.Join(" · ", missing)}");
            }

            // 아이콘 — 0번(대체)이 없으면 아이콘 없는 칸이 자리 표시 네모로 남는다
            if (catalog.GetItemIcon(0) == null)
            {
                report.AppendLine($"⚠️ 목록: 자원 대체 아이콘이 없다 — {ArtSpec.ItemIconsRoot}/{ArtSpec.ItemIconPrefix}0.png");
            }

            if (catalog.GetEquipIcon(0) == null)
            {
                report.AppendLine($"⚠️ 목록: 장비 대체 아이콘이 없다 — {ArtSpec.EquipIconsRoot}/{ArtSpec.EquipIconPrefix}0.png");
            }

            int noItemIcon  = GameTable.ItemTable.All.Count(row => !catalog.HasItemIcon(row.ItemTID));
            int noEquipIcon = GameTable.EquipTable.All.Count(row => !catalog.HasEquipIcon(row.EquipTID));

            if (noItemIcon + noEquipIcon > 0)
            {
                report.AppendLine($"ℹ️ 목록: 아이콘 없는 자원 {noItemIcon}종 · 장비 {noEquipIcon}종 — 0번 아이콘으로 그린다");
            }
        }

        // 해상도 기준 미달 — 칸·무대가 크게 늘려 픽셀이 굵어 보인다. 다시 그리거나(AI) 바꿀 후보 ('Art 규칙.md' 에셋 고르는 기준)
        private static void CheckResolution(StringBuilder report)
        {
            var lowIcons = new List<string>();

            foreach (IconRecipe recipe in FindAll<IconRecipe>())
            {
                foreach ((string kind, IconRecipe.Entry[] entries) in new[] { ("자원", recipe.Items), ("장비", recipe.Equips), ("산업", recipe.Industries), ("아티팩트", recipe.Artifacts) })
                {
                    foreach (IconRecipe.Entry entry in entries.Where(e => e.sprite != null))
                    {
                        RectInt bounds = ArtImage.FromSprite(entry.sprite!).OpaqueBounds();

                        if (Mathf.Max(bounds.width, bounds.height) < ArtSpec.IconMinSource)
                        {
                            lowIcons.Add($"{kind} {entry.tid}({Mathf.Max(bounds.width, bounds.height)}px)");
                        }
                    }
                }
            }

            ArtImage.ClearCache();

            if (lowIcons.Count > 0)
            {
                report.AppendLine($"ℹ️ 해상도: 원본이 {ArtSpec.IconMinSource}px 미만인 아이콘 {lowIcons.Count}개 — 칸이 크게 늘려 픽셀이 굵다\n   {string.Join(" · ", lowIcons)}");
            }

            var lowCharacters = FindAll<CharacterVisual>()
                .Where(visual => visual.CharacterScale > ArtSpec.CharacterMaxScale)
                .OrderByDescending(visual => visual.CharacterScale)
                .Select(visual => $"{visual.name}(×{visual.CharacterScale:0.##})")
                .ToList();

            if (lowCharacters.Count > 0)
            {
                report.AppendLine($"ℹ️ 해상도: 배율이 ×{ArtSpec.CharacterMaxScale}를 넘는 캐릭터 {lowCharacters.Count}명 — 원본이 작아 뭉툭하다\n   {string.Join(" · ", lowCharacters)}");
            }
        }

        // 아이콘 점검 기록 — 판정 뒤 엑셀 이름이 바뀌었으면 그림을 다시 봐야 한다. 대체 그림 수도 센다 ('tasks/art/T-189')
        private static void CheckIconNames(StringBuilder report)
        {
            var recipe = AssetDatabase.LoadAssetAtPath<IconRecipe>(ArtSpec.IconRecipePath);

            if (recipe == null)
            {
                return;
            }

            var names = new Dictionary<string, Dictionary<int, string>>
            {
                ["자원"]     = GameTable.ItemTable.All.ToDictionary(row => row.ItemTID, row => row.Name),
                ["장비"]     = GameTable.EquipTable.All.ToDictionary(row => row.EquipTID, row => row.Name),
                ["아티팩트"] = GameTable.ArtifactTable.All.ToDictionary(row => row.ArtifactTID, row => row.Name),
            };

            var renamed     = new List<string>();
            var notChecked  = new List<string>();
            var placeholder = 0;

            foreach ((string kind, IconRecipe.Entry[] entries) in new[] { ("자원", recipe.Items), ("장비", recipe.Equips), ("아티팩트", recipe.Artifacts) })
            {
                foreach (IconRecipe.Entry entry in entries.Where(e => e.tid > 0))
                {
                    if (entry.fit == IconRecipe.IconFit.Placeholder)
                    {
                        placeholder++;
                    }

                    if (entry.fit == IconRecipe.IconFit.Unchecked)
                    {
                        notChecked.Add($"{kind} {entry.tid}");
                    }
                    else if (names[kind].TryGetValue(entry.tid, out string now) && now != entry.checkedName)
                    {
                        renamed.Add($"{kind} {entry.tid}: {entry.checkedName} → {now} ({entry.checkedOn} 판정)");
                    }
                }
            }

            if (renamed.Count > 0)
            {
                report.AppendLine($"⚠️ 아이콘: 판정 뒤 이름이 바뀐 {renamed.Count}개 — 그림이 새 이름에 맞는지 다시 보고 레시피 판정을 고친다\n   {string.Join("\n   ", renamed)}");
            }

            if (notChecked.Count > 0)
            {
                report.AppendLine($"ℹ️ 아이콘: 판정 안 한 {notChecked.Count}개 — 레시피 'fit'·'checkedName'·'checkedOn'을 채운다\n   {string.Join(" · ", notChecked)}");
            }

            if (placeholder > 0)
            {
                report.AppendLine($"ℹ️ 아이콘: 이름과 안 맞는 대체 그림 {placeholder}개 — 다시 그릴 목록은 tasks/art/T-189");
            }

            var noIcon = GameTable.ItemTable.All.Where(row => recipe.Items.All(e => e.tid != row.ItemTID)).Select(row => $"{row.ItemTID} {row.Name}").ToList();

            if (noIcon.Count > 0)
            {
                report.AppendLine($"ℹ️ 아이콘: 레시피에 줄이 없는 자원 {noIcon.Count}종 — 0번 아이콘으로 보인다\n   {string.Join(" · ", noIcon)}");
            }
        }

        // 'Sounds'의 이름표가 모두 목록에서 찾아지는가 — 파일 이름을 바꾸거나 키를 잘못 적으면 게임은 조용히 소리 없이 돈다
        private static void CheckSounds(StringBuilder report)
        {
            // 목록을 방금 다시 썼을 수 있다 — 지난 찾기 결과를 비우고 다시 읽게 한다
            typeof(SoundCatalog).GetMethod("ResetStatics", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, null);

            var missing = typeof(Sounds).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(property => property.PropertyType == typeof(AudioClip) && property.GetValue(null) == null)
                .Select(property => property.Name)
                .ToList();

            if (missing.Count > 0)
            {
                report.AppendLine($"❌ 소리: 목록에서 못 찾는 이름표 {missing.Count}개 — 'audio/' 파일 이름과 'Sounds'의 키가 같은지 본다 · 목록만 다시 쓰기\n   {string.Join(" · ", missing)}");
            }
        }

        private static IEnumerable<T> FindAll<T>() where T : ScriptableObject
            => AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { ArtSpec.Root })
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(asset => asset != null);
    }
}
