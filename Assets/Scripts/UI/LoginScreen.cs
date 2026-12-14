using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using SonarTask.Services;

namespace SonarTask.UI
{
    public sealed class LoginScreen : SonarScreen
    {
        InputField passwordInput;
        Button loginButton;
        Text status;
        bool externalLaunching;
        bool consentGiven;

        public override void Build(ScreenManager m)
        {
            base.Build(m);
            var panel = transform.Find("LoginPanel");
            panel.Find("Title").GetComponent<Text>().text = AppState.ProductName;
            passwordInput = panel.Find("PasswordInput").GetComponent<InputField>();
            status = panel.Find("Status").GetComponent<Text>();
            loginButton = panel.Find("LoginButton").GetComponent<Button>();

            if (AppState.IsLocalWebDevelopment)
            {
                passwordInput.text = AppState.LocalWebDevPassword;
                status.text = "LOCAL WEBGL DEVELOPMENT MODE - bundled experiments; Settings and external-study URLs can be tested locally.";
            }
            else status.text = string.Empty;

            loginButton.onClick.RemoveAllListeners();
            loginButton.onClick.AddListener(() =>
            {
                status.text = "Signing in…";
                loginButton.interactable = false;
                StartCoroutine(AuthService.Login(passwordInput.text, r =>
                {
                    loginButton.interactable = true;
                    if (r.ok) m.Startup();
                    else status.text = r.message ?? "Login failed.";
                }));
            });

            if (ExternalStudyService.HasExternalLaunchParameters())
                StartCoroutine(BeginExternalLaunch());
        }

        IEnumerator BeginExternalLaunch()
        {
            externalLaunching = true;
            loginButton.interactable = false;
            passwordInput.interactable = false;
            status.text = "Validating external-study launch…";

            ExternalLaunchReply reply = null;
            yield return ExternalStudyService.BeginFromCurrentUrl(x => reply = x);

            if (reply == null || !reply.ok)
            {
                externalLaunching = false;
                loginButton.interactable = true;
                passwordInput.interactable = true;
                status.text = "External-study launch failed: " + (reply?.message ?? "No response from server.") + "\nYou can still use the normal operator login below.";
                yield break;
            }

            ExternalStudyService.Apply(reply);
            if (reply.completed && !string.IsNullOrWhiteSpace(reply.debriefingMarkdown))
            {
                // Reload after completion: show the debriefing again, with the code when one was issued.
                status.text = "This participant has already completed the assigned external-study sequence.";
                CompletionOverlay.Show(Manager.Root, "Study Complete",
                    CompletionOverlay.BuildMarkdown(reply.debriefingMarkdown, null, reply.completionCode, reply.completionUrl, reply.testMode),
                    reply.completionCode, reply.completionUrl, reply.testMode);
                yield break;
            }
            if (reply.completed && !string.IsNullOrEmpty(reply.completionCode))
            {
                // Re-show the code issued at completion so a participant who closed the tab can still submit it.
                status.text = "This participant has already completed the assigned external-study sequence.";
                ShowCompletedWithCode(reply);
                yield break;
            }
            if (reply.completed)
            {
                status.text = "This participant has already completed the assigned external-study sequence.";
                if (!string.IsNullOrWhiteSpace(reply.completionUrl) && reply.testMode)
                    ExternalStudyService.CompleteStudy(Manager.Root, reply.completionUrl, true);
                else if (!string.IsNullOrWhiteSpace(reply.completionUrl))
                {
                    status.text += " Redirecting to the recruitment provider…";
                    yield return new WaitForSecondsRealtime(.5f);
                    WebBrowserBridge.NavigateUrl(reply.completionUrl);
                }
                yield break;
            }

            status.text = $"Assigned {reply.assignmentGroup}: {reply.experimentPackage}";
            string loadError = null;
            bool loaded = false;
            yield return ExternalStudyService.LoadCurrentExperiment(() => loaded = true, e => loadError = e);
            if (!loaded)
            {
                externalLaunching = false;
                loginButton.interactable = true;
                passwordInput.interactable = true;
                status.text = "External-study experiment could not be loaded: " + loadError;
                yield break;
            }

            // The participant must click something before the study starts: browsers block media with sound
            // (instruction videos, experiment audio) until the page has had a user gesture. The consent
            // form's "I Consent" button is that gesture; otherwise a short Begin prompt provides it.
            if (AppState.ExternalConsentRequired) yield return ConsentFlow();
            else yield return BeginGate();

            ExternalStudyService.RouteAfterLoad(Manager);
        }

        IEnumerator ConsentFlow()
        {
            status.text = "Please review the consent form.";
            while (true)
            {
                consentGiven = false;
                string fileName = string.IsNullOrWhiteSpace(AppState.ExternalConsentFileName) ? "ConsentForm.pdf" : AppState.ExternalConsentFileName;
                if (AppState.IsLocalWebDevelopment)
                    WebBrowserBridge.ShowConsent(gameObject, nameof(OnConsentMessage), "Consent Form", "", "", fileName, ExternalStudyService.LocalConsentKey(AppState.ExternalStudyId));
                else
                    WebBrowserBridge.ShowConsent(gameObject, nameof(OnConsentMessage), "Consent Form", "/api/external/consent", "/api/external/consent?download=1", fileName, "");
                yield return new WaitUntil(() => consentGiven);

                status.text = "Recording consent…";
                bool done = false, ok = false; string error = null;
                yield return ExternalStudyService.RecordConsent((success, e) => { ok = success; error = e; done = true; });
                yield return new WaitUntil(() => done);
                if (ok) { status.text = ""; yield break; }

                bool retry = false;
                Modal.Show(Manager.Root, "Unable to record consent", "Your consent could not be saved.\n\n" + (error ?? "Unknown error"), () => retry = true, null, "Try Again");
                yield return new WaitUntil(() => retry);
            }
        }

        public void OnConsentMessage(string message)
        {
            if (message == "CONSENT") consentGiven = true;
        }

        IEnumerator BeginGate()
        {
            bool begin = false;
            string name = AppState.LoadedDefinition?.RunName ?? AppState.SelectedPackage;
            string message = "You are about to start: <b>" + name + "</b>";
            if (AppState.ExternalExperimentSequence.Count > 1)
                message += $"\n(Part {AppState.ExternalSequenceIndex + 1} of {AppState.ExternalExperimentSequence.Count})";
            message += "\n\nSelect Begin when you are ready.";
            status.text = "";
            Modal.Show(Manager.Root, "Ready to Begin", message, () => begin = true, null, "Begin");
            yield return new WaitUntil(() => begin);
        }

        void ShowCompletedWithCode(ExternalLaunchReply reply)
        {
            bool hasUrl = !string.IsNullOrWhiteSpace(reply.completionUrl);
            string message = "You have already completed this study.\n\nYour completion code is:\n<size=24><b>" + reply.completionCode + "</b></size>\nPlease write it down or press Copy Code before continuing." +
                "\n\n" + ExternalStudyService.CompletionClosingLine(reply.completionUrl, reply.testMode, false);
            Modal.Show(Manager.Root, "Study Complete", message,
                () => {
                    if (!hasUrl) return;
                    // Modal closes on any button; a test run re-shows this popup beneath the test notice.
                    if (reply.testMode) ShowCompletedWithCode(reply);
                    ExternalStudyService.CompleteStudy(Manager.Root, reply.completionUrl, reply.testMode);
                },
                () => { WebBrowserBridge.CopyText(reply.completionCode); ShowCompletedWithCode(reply); },
                hasUrl ? "Complete Study" : "OK", "Copy Code");
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (externalLaunching || kb == null || loginButton == null || passwordInput == null || !loginButton.interactable) return;
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                loginButton.onClick.Invoke();
        }
    }

    static class RectExt
    {
        public static void Fill(this RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
