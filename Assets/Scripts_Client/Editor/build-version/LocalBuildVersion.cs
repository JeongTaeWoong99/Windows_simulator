using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DesktopWindowControl.EditorTools
{
	// 에디터에서 손으로 뽑는 빌드에 '<회차>.local+<커밋 해시>'를 버전으로 넣는다 (T-239).
	// CI 빌드는 'client-ci.yml'이 넣는다 — 여기서 덮지 않는다. 회차 계산은 그쪽 '버전 정하기'와 같아야 한다.
	//
	// 빌드가 끝나면 'ProjectSettings'의 버전을 기본값으로 되돌린다 — 안 되돌리면 빌드할 때마다 커밋할 것이 생긴다.
	internal sealed class LocalBuildVersion : IPreprocessBuildWithReport, IPostprocessBuildWithReport
	{
		private const string DefaultVersion = "1.0";
		private const string LocalMark      = ".local+";
		private const int    RoundDays      = 14;
		private const int    HashLength     = 7;

		// 회차를 세는 기준 회의 날 — 요일이나 주기가 바뀌면 'client-ci.yml'과 함께 고친다
		private static readonly DateTime FirstRound = new(2026, 12, 19);

		public int callbackOrder => 0;

		public void OnPreprocessBuild(BuildReport report)
		{
			// 빌드 도중 에디터가 꺼져 로컬 버전이 남았으면 다시 넣는다. 그 밖의 값은 CI가 넣은 것이다
			if (PlayerSettings.bundleVersion != DefaultVersion && !IsLocal(PlayerSettings.bundleVersion))
			{
				return;
			}

			PlayerSettings.bundleVersion = Create(DateTime.Today, EditorGit.Run("rev-parse", "HEAD"));
			Debug.Log($"[빌드] 버전 {PlayerSettings.bundleVersion}");

			// 실패하거나 취소한 빌드는 'OnPostprocessBuild'가 불리지 않는다 — 다음 에디터 프레임에 되돌린다
			EditorApplication.delayCall += RestoreWhenIdle;
		}

		// 이때는 버전이 이미 빌드 파일에 적혀 있다. 'delayCall'만 믿으면 에디터가 뒤에 있을 때 되돌리기가 밀린다(2026-12-15 실측)
		public void OnPostprocessBuild(BuildReport report)
		{
			Restore();
		}

		// 예: 2026-12-15 → "261219.local+8bb423a"
		internal static string Create(DateTime today, string? commit)
		{
			int      days  = Math.Max(0, (today.Date - FirstRound).Days);
			int      ahead = (days + RoundDays - 1) / RoundDays * RoundDays;
			DateTime round = FirstRound.AddDays(ahead);
			string   hash  = string.IsNullOrWhiteSpace(commit) ? "nogit" : commit.Trim();

			return $"{round:yyMMdd}{LocalMark}{hash[..Math.Min(HashLength, hash.Length)]}";
		}

		// 빌드 도중 스크립트가 다시 로드되면 'delayCall'이 사라진다 — 로드될 때도 되돌린다
		[InitializeOnLoadMethod]
		private static void RestoreOnLoad()
		{
			EditorApplication.delayCall += RestoreWhenIdle;
		}

		private static void RestoreWhenIdle()
		{
			if (BuildPipeline.isBuildingPlayer)
			{
				EditorApplication.delayCall += RestoreWhenIdle;

				return;
			}

			Restore();
		}

		private static void Restore()
		{
			if (!IsLocal(PlayerSettings.bundleVersion))
			{
				return;
			}

			PlayerSettings.bundleVersion = DefaultVersion;
			AssetDatabase.SaveAssets();
		}

		private static bool IsLocal(string version) => version.Contains(LocalMark);
	}
}
