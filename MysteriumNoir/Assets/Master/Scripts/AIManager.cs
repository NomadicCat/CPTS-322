using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

// CHAT OBJECTS =======================================================================
#region Chat Objects
[Serializable]
class ChatCompletionRequest
{
    public string model;
    public ChatMessage[] messages;

    public ChatCompletionRequest(string model, ChatMessage[] messages)
    {
        this.model = model;
        this.messages = messages;
    }
}

[Serializable]
public class ChatMessage
{
    public string role;
    public string content;

    public ChatMessage(string role, string content)
    {
        this.role = role;
        this.content = content;
    }
}

[Serializable]
class ChatCompletionResponse
{
    public ChatChoice[] choices;
}

[Serializable]
class ChatChoice
{
    public ChatMessage message;
}
#endregion

public class AIManager : MonoBehaviour
{
    // VARIABLES ==========================================================
    #region Variables and Instance
    private static AIManager instance;
    //Finds the instance in the scene, or creates one if none exists, so AI
    //calls work even when no AIManager object has been placed in the scene.
    public static AIManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<AIManager>();
                if (instance == null)
                {
                    instance = new GameObject("AIManager").AddComponent<AIManager>();
                }
            }
            return instance;
        }
        private set { instance = value; }
    }

    [SerializeField] private string model = "gpt-4o-mini";

    private string apiKey;
    private string apiKeyError;
    private Task apiKeyLoading = Task.CompletedTask;
    private string proxyUrl;
    private string turnstileSiteKey;
    private string proxySessionToken;
    private DateTime proxySessionExpires;
    private Task proxySessionLoading;
    private TaskCompletionSource<WebSession> webSessionCompletion;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

#if UNITY_WEBGL && !UNITY_EDITOR
        apiKeyLoading = LoadWebConfiguration();
#else
        LoadLocalAPIKey();
#endif
    }
    #endregion

    // LOAD API KEY ==========================================================
    #region Load API Key

    [Serializable]
    private class APIKeyClass
    {
        public string apiKey;
    }
    
    private void LoadLocalAPIKey()
    {
        DirectoryInfo projectDirectory = Directory.GetParent(Application.dataPath);
        string path = Path.Combine(projectDirectory.FullName, "api-key.json");
#if UNITY_EDITOR
        if (!File.Exists(path) && projectDirectory.Parent != null)
            path = Path.Combine(projectDirectory.Parent.FullName, "api-key.json");
#endif

        if (!File.Exists(path))
        {
            apiKeyError = "OpenAI API key file not found. See the README for setup.";
            Debug.LogError(apiKeyError, this);
            return;
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (IOException exception)
        {
            apiKeyError = "Unable to read the OpenAI API key file.";
            Debug.LogException(exception, this);
            return;
        }
        catch (UnauthorizedAccessException exception)
        {
            apiKeyError = "Access to the OpenAI API key file was denied.";
            Debug.LogException(exception, this);
            return;
        }

        ApplyAPIKeyConfiguration(json);
    }

    [Serializable]
    private class WebConfiguration
    {
        public string proxyUrl;
        public string turnstileSiteKey;
    }

    [Serializable]
    private class WebSession
    {
        public string sessionToken;
        public int expiresIn;
        public string error;
    }

    [Serializable]
    private class ProxyChatRequest
    {
        public ChatMessage[] messages;
    }

    private async Task LoadWebConfiguration()
    {
        string url = Application.streamingAssetsPath.TrimEnd('/') + "/ai-config.json";
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 30;
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
            {
                apiKeyError = "Unable to load StreamingAssets/ai-config.json (HTTP " +
                    request.responseCode + "). See the README for WebGL setup.";
                Debug.LogError(apiKeyError, this);
                return;
            }

            ApplyWebConfiguration(request.downloadHandler.text);
        }
    }

    private void ApplyWebConfiguration(string json)
    {
        WebConfiguration config;
        try
        {
            config = JsonUtility.FromJson<WebConfiguration>(json);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException("The public WebGL AI configuration is not valid JSON.", exception);
        }

        if (config == null || !Uri.TryCreate(config.proxyUrl, UriKind.Absolute, out Uri uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) ||
            uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            string.IsNullOrWhiteSpace(config.turnstileSiteKey))
            throw new InvalidOperationException("Configure an HTTPS proxy origin and public Turnstile site key in ai-config.json.");

        proxyUrl = uri.GetLeftPart(UriPartial.Authority);
        turnstileSiteKey = config.turnstileSiteKey.Trim();
    }

    [UnityEngine.Scripting.Preserve]
    public void OnWebSession(string json)
    {
        if (webSessionCompletion == null)
            return;
        try
        {
            webSessionCompletion.TrySetResult(JsonUtility.FromJson<WebSession>(json));
        }
        catch (ArgumentException exception)
        {
            webSessionCompletion.TrySetException(new InvalidOperationException("Invalid player verification response.", exception));
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void MysteriumVerifyPlayer(string objectName, string proxyUrl, string siteKey);

    private async Task EnsureWebSession()
    {
        if (!string.IsNullOrEmpty(proxySessionToken) && DateTime.UtcNow < proxySessionExpires)
            return;
        if (proxySessionLoading == null || proxySessionLoading.IsCompleted)
            proxySessionLoading = VerifyWebPlayer();
        await proxySessionLoading;
    }

    private async Task VerifyWebPlayer()
    {
        webSessionCompletion = new TaskCompletionSource<WebSession>();
        try
        {
            MysteriumVerifyPlayer(gameObject.name, proxyUrl, turnstileSiteKey);
            DateTime deadline = DateTime.UtcNow.AddMinutes(3);
            while (!webSessionCompletion.Task.IsCompleted && DateTime.UtcNow < deadline)
                await Task.Yield();
            if (!webSessionCompletion.Task.IsCompleted)
                throw new InvalidOperationException("Player verification timed out. Start the case again to retry.");
            WebSession session = await webSessionCompletion.Task;
            if (session == null || !string.IsNullOrEmpty(session.error) ||
                string.IsNullOrWhiteSpace(session.sessionToken) || session.expiresIn < 60 || session.expiresIn > 3600)
                throw new InvalidOperationException(session?.error ?? "Player verification did not provide a valid session.");
            proxySessionToken = session.sessionToken;
            proxySessionExpires = DateTime.UtcNow.AddSeconds(session.expiresIn - 30);
        }
        finally
        {
            webSessionCompletion = null;
        }
    }

    private async Task<string> GenerateWebResponse(List<ChatMessage> messages)
    {
        if (string.IsNullOrWhiteSpace(proxyUrl))
            throw new InvalidOperationException(apiKeyError ?? "The WebGL AI backend is not configured.");
        await EnsureWebSession();
        string json = JsonUtility.ToJson(new ProxyChatRequest { messages = messages.ToArray() });
        using (UnityWebRequest request = new UnityWebRequest(proxyUrl + "/chat", UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 65;
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + proxySessionToken);
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone)
                await Task.Yield();
            if (request.result != UnityWebRequest.Result.Success)
            {
                if (request.responseCode == 401)
                {
                    proxySessionToken = null;
                    throw new InvalidOperationException("Player verification expired. Start the case again to verify.");
                }
                if (request.responseCode == 429)
                    throw new InvalidOperationException("The game's AI is busy or its usage allowance has been reached. Try again later.");
                if (request.responseCode == 413)
                    throw new InvalidOperationException("The conversation is too long. Start a new case.");
                throw new InvalidOperationException("The game's AI backend could not complete the request (HTTP " +
                    request.responseCode + "). Contact the publisher if this continues.");
            }
            return ReadResponse(request.downloadHandler.text);
        }
    }
#endif

    private void ApplyAPIKeyConfiguration(string json)
    {
        APIKeyClass config;
        try
        {
            config = JsonUtility.FromJson<APIKeyClass>(json);
        }
        catch (ArgumentException exception)
        {
            apiKeyError = "The OpenAI API key file is not valid JSON.";
            Debug.LogException(exception, this);
            return;
        }

        if (config == null ||string.IsNullOrWhiteSpace(config.apiKey))
        {
            apiKeyError = "The OpenAI API key file must contain a non-empty apiKey field.";
            Debug.LogError(apiKeyError, this);
            return;
        }

        apiKey = config.apiKey.Trim();
    }
    #endregion

    
    // GENERATE RESPONSE ==============================================================
    #region Generate Response
    public async Task<string> GenerateResponse(string input)
    {
        return await GenerateResponse(new List<ChatMessage> {new ChatMessage("user", input)});
    }

    public async Task<string> GenerateResponse(List<ChatMessage> messages)
    {
        await apiKeyLoading;
#if UNITY_WEBGL && !UNITY_EDITOR
        return await GenerateWebResponse(messages);
#else
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException(apiKeyError ?? "OpenAI API key is not configured.");

        ChatCompletionRequest requestBody = new ChatCompletionRequest(model, messages.ToArray());

        string json = JsonUtility.ToJson(requestBody);
        byte[] body = Encoding.UTF8.GetBytes(json);

        using (UnityWebRequest request = new UnityWebRequest(
            "https://api.openai.com/v1/chat/completions",
            UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 30;
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + apiKey);

            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                await Task.Yield();
            }

            if (request.result != UnityWebRequest.Result.Success)
            {
                if (request.responseCode == 401 || request.responseCode == 403)
                    throw new InvalidOperationException("OpenAI authentication failed. Check the API key and its permissions.");
                if (request.responseCode == 429)
                    throw new InvalidOperationException("OpenAI rate limit or quota reached. Check the account and try again.");
                throw new InvalidOperationException("OpenAI request failed (HTTP " + request.responseCode + "): " + request.error);
            }

            return ReadResponse(request.downloadHandler.text);
        }
#endif
    }

    private static string ReadResponse(string json)
    {
        ChatCompletionResponse response;
        try
        {
            response = JsonUtility.FromJson<ChatCompletionResponse>(json);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException("The AI service returned malformed JSON.", exception);
        }

        if (response == null || response.choices == null || response.choices.Length == 0 ||
            response.choices[0] == null || response.choices[0].message == null ||
            string.IsNullOrWhiteSpace(response.choices[0].message.content))
            throw new InvalidOperationException("The AI service returned an empty or invalid response.");
        return response.choices[0].message.content.Trim();
    }
    #endregion
}