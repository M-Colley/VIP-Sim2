using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;
using Newtonsoft.Json;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;

public class FirestoreRESTManager : MonoBehaviour
{

    private const string FilePath = "UUID.data";// Local file path
    private const string LogFilePath = "log.json";

    private UserSessionData sessionData;
    private string firestoreUrl = "https://vip-sim-default-rtdb.europe-west1.firebasedatabase.app/";

    [Header("Study instrumentation")]
    [Tooltip("Show the end-of-session questionnaire (SUS rating, accessibility rating, " +
             "learnings, open feedback) and upload the session record.\n\n" +
             "OFF by default. This is instrumentation for the UIST'25 participatory " +
             "study, not a feature of the tool: it uploads a persistent UUID plus every " +
             "application captured, every symptom toggled and every eye-tracker click to " +
             "a Firebase realtime database. Nobody outside that study should be sending " +
             "us their data without having agreed to it, and it should not be the default " +
             "for someone who just downloaded a vision-impairment simulator.\n\n" +
             "Turn it on when running a study session.")]
    [SerializeField] private bool enableSessionQuestionnaire = false;

    /// <summary>Whether study instrumentation is active, for UI that shows/hides the questionnaire.</summary>
    public bool QuestionnaireEnabled => enableSessionQuestionnaire;

    [Tooltip("Upload session data to the remote endpoint. OFF by default, deliberately.\n\n" +
             "VIP-Sim records which programs were captured, which impairments were enabled and " +
             "at what severity, and free-text feedback; the app also drives a webcam for gaze " +
             "tracking. Sending that anywhere needs a lawful basis, a privacy notice and " +
             "recorded consent, and must never happen silently. Switch this on only once " +
             "participants have actually consented.")]
    [SerializeField] private bool telemetryEnabled = false;

    [Tooltip("Optional. The questionnaire panel, hidden automatically when the " +
             "questionnaire is disabled so the end-of-session button just exits.")]
    [SerializeField] private GameObject questionnairePanel;

    // Inspector variables
    public TMP_InputField learningsInputField;
    public TMP_InputField openFeedbackInputField;

    public ToggleGroup ratingSuSToggleGroup;
    public ToggleGroup ratingLearnedAccessibilityToggleGroup;


    void Start()
    {
        if (questionnairePanel != null)
            questionnairePanel.SetActive(enableSessionQuestionnaire);

        if (!enableSessionQuestionnaire)
        {
            // Do not even mint a UUID: with the questionnaire off nothing is
            // uploaded, so there is no identifier to correlate and no reason to
            // persist one to disk.
            return;
        }

        string uuid = LoadUUID();

        // Initialize session data
        sessionData = new UserSessionData
        {
            UUID = uuid,
            StartOfSession = DateTime.UtcNow.ToString("o"),
            ActivePrograms = new List<ProgramActivity>(),
            EyeTrackerClicks = new List<ButtonClick>(),
            SaveLoadClicks = new List<ButtonClick>(),
            Impairments = new List<ImpairmentClick>(),
            Learnings = "",
            OpenFeedback = ""
        };
    }

    private string LoadUUID()
    {
        string fullPath = Path.Combine(Application.persistentDataPath, FilePath);

        if (File.Exists(fullPath))
        {
            return File.ReadAllText(fullPath); // Load existing UUID
        }
        else
        {
            string newUUID = Guid.NewGuid().ToString();
            File.WriteAllText(fullPath, newUUID); // Save new UUID to file
            return newUUID;
        }
    }

    public void OnProgramClick(string programName)
    {
        // No-op when study instrumentation is off: sessionData is never
        // allocated in that case, so this would otherwise throw on every click.
        if (!enableSessionQuestionnaire) return;

        sessionData.ActivePrograms.Add(new ProgramActivity(programName, DateTime.UtcNow.ToString("o")));
        Debug.Log($"Program clicked at {DateTime.UtcNow}");   // no title: users send this log in
    }

    public void OnButtonClick(string buttonType)
    {
        // No-op when study instrumentation is off: sessionData is never
        // allocated in that case, so this would otherwise throw on every click.
        if (!enableSessionQuestionnaire) return;

        sessionData.EyeTrackerClicks.Add(new ButtonClick(buttonType, DateTime.UtcNow.ToString("o")));
        Debug.Log($"Button {buttonType} clicked at {DateTime.UtcNow}");
    }

    public void OnImpairmentClick(string impairmentName, float severity)
    {
        // No-op when study instrumentation is off: sessionData is never
        // allocated in that case, so this would otherwise throw on every click.
        if (!enableSessionQuestionnaire) return;

        sessionData.Impairments.Add(new ImpairmentClick(impairmentName, severity, DateTime.UtcNow.ToString("o")));
        Debug.Log($"Impairment {impairmentName} clicked with severity {severity} at {DateTime.UtcNow}");
    }

    public void OnEndSessionButtonPressed()
    {
        // With the questionnaire disabled this button is just "quit": no ratings
        // are collected and nothing is uploaded.
        if (!enableSessionQuestionnaire)
        {
            Application.Quit();
            return;
        }

        // Holen der Benutzer-Eingaben
        int ratingSuS = GetSelectedToggleValue(ratingSuSToggleGroup);
        int ratingLearnedAccessibility = GetSelectedToggleValue(ratingLearnedAccessibilityToggleGroup);
        string learnings = learningsInputField.text;
        string openFeedback = openFeedbackInputField.text;

        // Setze die Werte im sessionData-Objekt
        sessionData.EndOfSession = System.DateTime.UtcNow.ToString("o");
        sessionData.Rating_SuS = ratingSuS;
        sessionData.Rating_LearnedAccessibility = ratingLearnedAccessibility;
        sessionData.Learnings = learnings;
        sessionData.OpenFeedback = openFeedback;

        // Jetzt die sessionData an Firestore senden (siehe vorherige Loesung)
        string jsonData = JsonUtility.ToJson(sessionData);
        StartCoroutine(SendSessionDataToFirestore(jsonData));
    }

    private int GetSelectedToggleValue(ToggleGroup toggleGroup)
    {
        if (toggleGroup == null)
        {
            Debug.LogWarning("Toggle group reference is missing.");
            return 0;
        }

        Toggle selectedToggle = toggleGroup.ActiveToggles().FirstOrDefault();
        if (selectedToggle == null)
        {
            Debug.LogWarning("No toggle is currently selected.");
            return 0;
        }

        string labelText = null;

        Text legacyText = selectedToggle.GetComponentInChildren<Text>();
        if (legacyText != null)
        {
            labelText = legacyText.text;
        }
        else
        {
            TMP_Text tmpText = selectedToggle.GetComponentInChildren<TMP_Text>();
            if (tmpText != null)
            {
                labelText = tmpText.text;
            }
        }

        if (string.IsNullOrEmpty(labelText))
        {
            Debug.LogWarning("Selected toggle does not contain any readable text.");
            return 0;
        }

        Match match = Regex.Match(labelText, @"\d+");
        if (match.Success && int.TryParse(match.Value, out int value))
        {
            return value;
        }

        Debug.LogWarning($"Unable to parse numeric value from toggle label '{labelText}'.");
        return 0;
    }


    private IEnumerator SendSessionDataToFirestore(string jsonData)
    {
        // Consent gate. Off unless explicitly switched on.
        //
        // This is the single point at which session data leaves the machine, so it is the
        // right place to enforce it: everything upstream only accumulates in memory.
        //
        // VIP-Sim records which programs were captured, which impairments were enabled and
        // at what severity, plus free-text feedback, and the app also drives a webcam for
        // gaze tracking. For a research instrument used with participants -- let alone a
        // product sold in the EU -- that needs a lawful basis, a privacy notice and a
        // recorded consent, and it must not happen silently by default. Defaulting to off
        // is the part that can be decided in code; the rest is a policy question for
        // whoever runs the study or ships the product.
        if (!telemetryEnabled || !VipSimPolicy.TelemetryAllowed)
        {
            Debug.Log("[Telemetry] Session upload skipped: telemetry is disabled. " +
                      "Enable it on FirestoreRESTManager only once participants have consented.");
            // The record stays on this machine and the button still ends the session. Both were
            // skipped, so a study without upload lost its answers.
            SaveLogLocally(jsonData);
            Application.Quit();
            yield break;
        }

        string url = $"ANON";

        var requestBody = new
        {
            returnSecureToken = true
        };

        string jData = JsonUtility.ToJson(requestBody);

        FirebaseResponse response;

        using (UnityWebRequest authRequest = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
        {
            byte[] authBodyRaw = System.Text.Encoding.UTF8.GetBytes(jData);
            authRequest.uploadHandler = new UploadHandlerRaw(authBodyRaw);
            authRequest.downloadHandler = new DownloadHandlerBuffer();
            authRequest.SetRequestHeader("Content-Type", "application/json");

            yield return authRequest.SendWebRequest();

            if (authRequest.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Fehler bei der Anmeldung: " + authRequest.error);
                SaveLogLocally(jsonData);
                Application.Quit();
                yield break;
            }

            response = JsonConvert.DeserializeObject<FirebaseResponse>(authRequest.downloadHandler.text);
            if (response == null || string.IsNullOrEmpty(response.idToken))
            {
                Debug.LogError("Failed to parse authentication response or missing ID token.");
                SaveLogLocally(jsonData);
                Application.Quit();
                yield break;
            }
        }

        using (UnityWebRequest request = new UnityWebRequest(firestoreUrl + sessionData.UUID.ToString() + ".json?auth=" + response.idToken, UnityWebRequest.kHttpVerbPOST))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonData);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Debug.Log("Session data successfully sent to Firestore.");
            }
            else
            {
                Debug.LogError("Error sending session data: " + request.error);
            }
        }

        SaveLogLocally(jsonData);

        Application.Quit();

    }


    private void SaveLogLocally(string jsonData)
    {
        string fullPath = Path.Combine(Application.persistentDataPath, LogFilePath);

        try
        {
            // Append log data to the local backup file
            File.AppendAllText(fullPath, jsonData + "\n");
            Debug.Log("Log saved locally as a backup.");
        }
        catch (IOException e)
        {
            Debug.LogError("Failed to save log locally: " + e.Message);
        }
    }

    // Klasse zum Speichern der Antwort-Daten
    private class FirebaseResponse
    {
        public string idToken;
        public string refreshToken;
        public string expiresIn;
        public string localId;
    }
}

[Serializable]
public class UserSessionData
{
    public string UUID;
    public string StartOfSession;
    public string EndOfSession;
    public List<ProgramActivity> ActivePrograms;
    public List<ButtonClick> EyeTrackerClicks;
    public List<ButtonClick> SaveLoadClicks;
    public List<ImpairmentClick> Impairments;
    public int Rating_SuS;
    public int Rating_LearnedAccessibility;
    public string Learnings;
    public string OpenFeedback;

    public UserSessionData()
    {
        ActivePrograms = new List<ProgramActivity>();
        EyeTrackerClicks = new List<ButtonClick>();
        SaveLoadClicks = new List<ButtonClick>();
        Impairments = new List<ImpairmentClick>();
    }
}

[Serializable]
public class ProgramActivity
{
    public string ProgramName;
    public string TimeClicked;

    public ProgramActivity(string programName, string timeClicked)
    {
        ProgramName = programName;
        TimeClicked = timeClicked;
    }
}

[Serializable]
public class ButtonClick
{
    public string ButtonType;
    public string TimeClicked;

    public ButtonClick(string buttonType, string timeClicked)
    {
        ButtonType = buttonType;
        TimeClicked = timeClicked;
    }
}

[Serializable]
public class ImpairmentClick
{
    public string ImpairmentName;
    public float Severity;
    public string TimeClicked;

    public ImpairmentClick(string impairmentName, float severity, string timeClicked)
    {
        ImpairmentName = impairmentName;
        Severity = severity;
        TimeClicked = timeClicked;
    }
}
