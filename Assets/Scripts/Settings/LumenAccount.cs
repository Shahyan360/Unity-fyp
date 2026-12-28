using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Optional local Lumen account. Accounts live in the desktop runtime's SQLite store
/// (embodied-ai-backend/accounts.py); the player keeps only a bearer token and display name.
/// Exploring never requires an account.
/// </summary>
public static class LumenAccount
{
    [Serializable] public sealed class User { public string id, name, email; public double created_at; }
    [Serializable] public sealed class Progress
    {
        public string[] worlds_visited = Array.Empty<string>();
        public int total_conversations, discovery_count, streak_days;
        public float completion;
        public string last_world;
    }
    [Serializable] private sealed class AuthResponse { public string token, error; public User user; public Progress progress; }
    [Serializable] private sealed class SignupRequest { public string name, email, password; }
    [Serializable] private sealed class LoginRequest { public string email, password; }
    [Serializable] private sealed class EventRequest { public string type, world, item; }

    private const string TokenKey = "Lumen.Account.Token";
    private const string NameKey = "Lumen.Account.Name";
    private const string EmailKey = "Lumen.Account.Email";

    public static event Action Changed;
    public static Progress LatestProgress { get; private set; }
    public static bool SignedIn => !string.IsNullOrEmpty(LumenPreferences.GetString(TokenKey));
    public static string DisplayName => LumenPreferences.GetString(NameKey);
    public static string Email => LumenPreferences.GetString(EmailKey);
    public static string FirstName
    {
        get
        {
            string name = DisplayName.Trim();
            int space = name.IndexOf(' ');
            return space > 0 ? name.Substring(0, space) : name;
        }
    }

    /// <summary>Context fragment the backend reads with its "visitor name=" pattern.</summary>
    public static string ContextFragment
    {
        get
        {
            if (!SignedIn || string.IsNullOrWhiteSpace(FirstName)) return string.Empty;
            string safe = FirstName.Replace(";", " ").Replace(",", " ").Replace(".", " ").Trim();
            return safe.Length == 0 ? string.Empty : " visitor name=" + safe + ";";
        }
    }

    public static string BackendUrl
    {
        get
        {
            var config = UnityEngine.Object.FindAnyObjectByType<AppConfig>();
            if (config != null && !string.IsNullOrWhiteSpace(config.backendUrl)) return config.backendUrl.TrimEnd('/');
            string configured = Environment.GetEnvironmentVariable("LUMEN_BACKEND_URL");
            if (Uri.TryCreate(configured, UriKind.Absolute, out var address) && address.IsLoopback) return configured.TrimEnd('/');
            return "http://127.0.0.1:5000";
        }
    }

    public static void SignUp(string name, string email, string password, Action<bool, string> done) =>
        Runner.Run(Authenticate("/auth/signup", JsonUtility.ToJson(new SignupRequest { name = name, email = email, password = password }), done));

    public static void SignIn(string email, string password, Action<bool, string> done) =>
        Runner.Run(Authenticate("/auth/login", JsonUtility.ToJson(new LoginRequest { email = email, password = password }), done));

    public static void SignOut()
    {
        string token = LumenPreferences.GetString(TokenKey);
        if (!string.IsNullOrEmpty(token)) Runner.Run(Send("POST", "/auth/logout", "{}", token, null));
        LumenPreferences.DeleteKey(TokenKey);
        LumenPreferences.DeleteKey(NameKey);
        LumenPreferences.DeleteKey(EmailKey);
        LumenPreferences.Save();
        LatestProgress = null;
        Changed?.Invoke();
    }

    /// <summary>Refreshes the profile and progress; signs out locally if the token was revoked.</summary>
    public static void Refresh(Action done = null)
    {
        string token = LumenPreferences.GetString(TokenKey);
        if (string.IsNullOrEmpty(token)) { done?.Invoke(); return; }
        Runner.Run(Send("GET", "/auth/me", null, token, (code, body) =>
        {
            if (code == 401) SignOut();
            else if (code == 200) Store(Parse(body), keepToken: true);
            done?.Invoke();
        }));
    }

    /// <summary>Records a visit, conversation or discovery. Silent and best effort.</summary>
    public static void Record(string type, string world, string item = "")
    {
        string token = LumenPreferences.GetString(TokenKey);
        if (string.IsNullOrEmpty(token) || string.IsNullOrWhiteSpace(world)) return;
        string payload = JsonUtility.ToJson(new EventRequest { type = type, world = ScenarioRuntimeManager.NormalizeScenario(world), item = item ?? "" });
        Runner.Run(Send("POST", "/progress/event", payload, token, (code, body) =>
        {
            if (code != 200) return;
            try { LatestProgress = JsonUtility.FromJson<Progress>(body); Changed?.Invoke(); }
            catch (ArgumentException) { }
        }));
    }

    private static IEnumerator Authenticate(string path, string payload, Action<bool, string> done)
    {
        yield return Send("POST", path, payload, null, (code, body) =>
        {
            var response = Parse(body);
            if (code == 0) { done?.Invoke(false, "The local AI service isn't running. Start it, then try again."); return; }
            if ((code == 200 || code == 201) && response != null && !string.IsNullOrEmpty(response.token))
            {
                Store(response, keepToken: false);
                done?.Invoke(true, "Welcome, " + FirstName + ".");
            }
            else done?.Invoke(false, response != null && !string.IsNullOrEmpty(response.error) ? response.error : "Something went wrong. Please try again.");
        });
    }

    private static AuthResponse Parse(string body)
    {
        if (string.IsNullOrEmpty(body)) return null;
        try { return JsonUtility.FromJson<AuthResponse>(body); }
        catch (ArgumentException) { return null; }
    }

    private static void Store(AuthResponse response, bool keepToken)
    {
        if (response == null || response.user == null) return;
        if (!keepToken) LumenPreferences.SetString(TokenKey, response.token);
        LumenPreferences.SetString(NameKey, response.user.name ?? "");
        LumenPreferences.SetString(EmailKey, response.user.email ?? "");
        LumenPreferences.Save();
        if (response.progress != null) LatestProgress = response.progress;
        Changed?.Invoke();
    }

    private static IEnumerator Send(string method, string path, string json, string token, Action<long, string> done)
    {
        using var request = new UnityWebRequest(BackendUrl + path, method);
        if (json != null) request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        if (!string.IsNullOrEmpty(token)) request.SetRequestHeader("Authorization", "Bearer " + token);
        request.timeout = 12;
        yield return request.SendWebRequest();
        long code = request.result == UnityWebRequest.Result.ConnectionError ? 0 : request.responseCode;
        done?.Invoke(code, request.downloadHandler?.text ?? "");
    }

    /// <summary>Hidden host for account coroutines so requests survive scene changes.</summary>
    private sealed class Runner : MonoBehaviour
    {
        private static Runner host;
        public static void Run(IEnumerator routine)
        {
            if (host == null)
            {
                var go = new GameObject("Lumen account requests") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                host = go.AddComponent<Runner>();
            }
            host.StartCoroutine(routine);
        }
    }
}
