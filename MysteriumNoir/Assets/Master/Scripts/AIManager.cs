using System;
using System.Collections.Generic;
using System.IO;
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
        apiKeyLoading = LoadWebAPIKey();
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

    private async Task LoadWebAPIKey()
    {
        string url = Application.streamingAssetsPath.TrimEnd('/') + "/api-key.json";
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 30;
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
            {
                apiKeyError = "Unable to load StreamingAssets/api-key.json (HTTP " +
                    request.responseCode + "). See the README for WebGL setup.";
                Debug.LogError(apiKeyError, this);
                return;
            }

            ApplyAPIKeyConfiguration(request.downloadHandler.text);
        }
    }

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

            ChatCompletionResponse response;
            try
            {
                response = JsonUtility.FromJson<ChatCompletionResponse>(request.downloadHandler.text);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException("OpenAI returned malformed JSON.", exception);
            }

            if (response == null || response.choices == null || response.choices.Length == 0 ||
                response.choices[0] == null || response.choices[0].message == null ||
                string.IsNullOrWhiteSpace(response.choices[0].message.content))
            {
                throw new InvalidOperationException("OpenAI returned an empty or invalid response.");
            }

            return response.choices[0].message.content.Trim();
        }
    }
    #endregion
}