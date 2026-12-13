using TMPro;
using UnityEngine;

// 메인 캔버스 오른쪽 아래의 빌드 버전 — 플레이 피드백이 어느 빌드의 것인지 화면만 보고 알게 한다 (이슈 #198 · T-239)
//
// 버전은 클라이언트 CI가 '<회차>.<빌드 번호>+<커밋 해시>'로 넣는다 ('client-ci.yml'). 에디터와 손으로 뽑은 빌드는 '1.0' 그대로다.
[RequireComponent(typeof(TMP_Text))]
public class VersionLabelView : MonoBehaviour
{
    private void Start()
    {
        GetComponent<TMP_Text>().text = Format(Application.version);
    }

    // "261219.57+a1b2c3d" → "v261219.57 · a1b2c3d"
    private static string Format(string version)
    {
        return "v" + version.Replace("+", " · ");
    }
}
