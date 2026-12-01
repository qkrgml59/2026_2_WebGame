using System;
using UnityEngine;

/// <summary>
/// [역할]
/// 이번 프로토타입에 필요한 값만 PlayerPrefs로 저장/불러오기 합니다.
/// - 재화(Currency)
/// - 오늘 보상형 광고를 본 횟수 (날짜가 바뀌면 자동으로 0)
/// - 플레이어 ID (Firebase 기록 구분용, 처음 실행 시 자동 생성)
///
/// static 클래스라서 오브젝트에 붙이지 않고 어디서든 GameSave.Currency 처럼 사용합니다.
///
/// [웹(Cloudflare)에서의 저장]
/// Web 빌드에서는 PlayerPrefs가 브라우저 저장소(IndexedDB)에 저장됩니다.
/// 같은 브라우저로 같은 주소에 접속하면 값이 유지됩니다.
///
/// [초기화하고 싶을 때]
/// 에디터: Edit → Clear All PlayerPrefs
/// 브라우저: 해당 사이트의 사이트 데이터 삭제
/// </summary>
public static class GameSave
{
    // 저장 키 (다른 게임/값과 겹치지 않도록 astral_ 접두어 사용)
    private const string KeyCurrency = "astral_currency";
    private const string KeyAdDate = "astral_rewarded_date";
    private const string KeyAdCount = "astral_rewarded_count";
    private const string KeyPlayerId = "astral_player_id";

    // ─────────────────────────────────────────────
    // 재화
    // ─────────────────────────────────────────────

    public static int Currency
    {
        get { return PlayerPrefs.GetInt(KeyCurrency, 0); }
    }

    public static void AddCurrency(int amount)
    {
        PlayerPrefs.SetInt(KeyCurrency, Currency + amount);
        PlayerPrefs.Save(); // 웹에서는 Save()를 해야 즉시 브라우저에 기록됩니다.
    }

    // ─────────────────────────────────────────────
    // 보상형 광고 횟수 (하루 단위)
    // ─────────────────────────────────────────────

    /// <summary>오늘 날짜 문자열. 예: 2026-12-02 (기기 시간 기준)</summary>
    public static string Today
    {
        get { return DateTime.Now.ToString("yyyy-MM-dd"); }
    }

    /// <summary>오늘 본 보상형 광고 횟수. 저장된 날짜가 오늘이 아니면 0.</summary>
    public static int GetRewardedCountToday()
    {
        if (PlayerPrefs.GetString(KeyAdDate, "") != Today) return 0;
        return PlayerPrefs.GetInt(KeyAdCount, 0);
    }

    public static void IncreaseRewardedCountToday()
    {
        int count = GetRewardedCountToday() + 1;
        PlayerPrefs.SetString(KeyAdDate, Today);
        PlayerPrefs.SetInt(KeyAdCount, count);
        PlayerPrefs.Save();
    }

    // ─────────────────────────────────────────────
    // 플레이어 ID
    // ─────────────────────────────────────────────

    /// <summary>
    /// 이 기기(브라우저)를 구분하는 ID. 처음 요청할 때 무작위로 만들고 저장합니다.
    /// 예: p_3f9a1c2b7d4e
    /// </summary>
    public static string PlayerId
    {
        get
        {
            string id = PlayerPrefs.GetString(KeyPlayerId, "");
            if (string.IsNullOrEmpty(id))
            {
                id = "p_" + Guid.NewGuid().ToString("N").Substring(0, 12);
                PlayerPrefs.SetString(KeyPlayerId, id);
                PlayerPrefs.Save();
            }
            return id;
        }
    }
}
