using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Confiscated
{
    /// <summary>Round state: playing, caught, won. Restart reloads the scene for a clean slate.</summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { Playing, Caught, Won, Detention, Menu }

        public static GameManager Instance { get; private set; }

        [SerializeField] FirstPersonController player;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] PhoneRinger phoneRinger;
        [SerializeField] CaretakerAI caretaker;
        public OfficeMission officeMission;
        public DetentionController detention;
        public LockerStorageUI lockerUI;
        public SchoolPeriodController schoolPeriod;
        public bool PhoneStored => interactor != null && interactor.GetComponent<PlayerInventory>() != null && interactor.GetComponent<PlayerInventory>().PhoneStored;

        public State Current { get; private set; } = State.Playing;
        public bool IsPlaying => Current == State.Playing;
        public bool PhoneCollected { get; private set; }
        bool dayStarted;
        static bool retryChase;
        bool caretakerEndedRun;
        float retryAvailableAt;
        const float CreditsDelaySeconds = 6f;
        float creditsAt = -1f;
        bool creditsShown;
        EndRunMenu endMenu;
        /// <summary>The demo keeps its typed key line; the full game shows <see cref="EndRunMenu"/> buttons instead.</summary>
        static string Keys(string line)=>DemoBuild.On?line:"";

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            MainEntranceLighting.Install();
            if (GetComponent<PauseMenu>() == null) gameObject.AddComponent<PauseMenu>();
            endMenu = GetComponent<EndRunMenu>(); if (endMenu == null) endMenu = gameObject.AddComponent<EndRunMenu>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if(retryChase && SchoolRunController.Instance != null) { retryChase=false; StartCoroutine(BeginChaseRetry()); return; }
            // A new school day (title screen or a full restart), not a chase retry: the key has to be fetched again.
            SchoolRunController.KeyEarned=false;PhoneMessage.ResetSession();LibraryShadow.ResetSession();
            var menu=GetComponent<SchoolTitleMenu>();
            if(menu!=null&&menu.enabled){Current=State.Menu;menu.Show(this);}
            else BeginSchoolDay();
        }

        public void BeginSchoolDay()
        {
            if(dayStarted)return;dayStarted=true;
            StartSchoolPeriod();
        }

        void StartSchoolPeriod()
        {
            Current=State.Playing;
            GetComponent<DarkModeController>()?.Begin();
            // The window break-in is the old office chapter's brief. The school day sets its own objectives (SchoolPeriodController).
            if(schoolPeriod==null)HudController.Instance?.SetObjective("CONFISCATED!\nGet your phone back from the caretaker's office,\nthen escape through the window you came in.");
            else HudController.Instance?.SetObjective("");
            HudController.Instance?.SetPhoneState(HudController.PhoneState.Hidden, 0f);
            if (schoolPeriod != null) schoolPeriod.Begin();
            else if (officeMission != null) officeMission.Begin();
        }

        void Update()
        {
            if (SceneFader.Busy || PauseMenu.IsOpen || ComicDialogue.IsActive || Current == State.Menu || Current == State.Playing || Current == State.Detention) return;
            var kb = Keyboard.current;
            if (Time.unscaledTime < retryAvailableAt) return;
            if(kb!=null&&kb.mKey.wasPressedThisFrame){ReturnToTitle();return;}
            if(DemoBuild.On&&kb!=null&&kb.wKey.wasPressedThisFrame){DemoBuild.OpenStore();return;}
            // With the button menu up, Enter and Space press the selected button instead of always retrying.
            if (kb != null && (kb.rKey.wasPressedThisFrame || (!EndRunMenu.Visible && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))))
                Restart();
            if (!creditsShown && creditsAt >= 0 && Time.unscaledTime >= creditsAt)
            {
                creditsShown = true;
                if (DemoBuild.On) HudController.Instance?.ShowOverlay("THANKS FOR PLAYING", "A game by "+SchoolCredits.Creator+"\nTesters: "+SchoolCredits.TesterList+"\n\nThanks for playing CONFISCATED!\n\nR: retry   M: title / game modes"+(SchoolGameMode.DarkUnlocked?"\nDARK MODE UNLOCKED":""));
                else HudController.Instance?.ShowOverlay("THANKS FOR PLAYING!", "A game by "+SchoolCredits.Creator+"\nTesters: "+SchoolCredits.TesterList+(SchoolGameMode.DarkUnlocked?"\n\nDARK MODE UNLOCKED":""));
            }
        }
        /// <summary>Twitch chat's part in this run, credited by name, for the results screens (empty without chat).</summary>
        static string ChatReport(){var r=TwitchChaos.Instance!=null?TwitchChaos.Instance.Report():"";return r.Length>0?"\n\n"+r:"";}
        void ScheduleCredits() { creditsAt = Time.unscaledTime + CreditsDelaySeconds; creditsShown = false; }

        public void OnPhoneCollected(PlayerInteractor who)
        {
            PhoneCollected = true;
            if (SchoolRunController.Instance != null)
            {
                officeMission?.PhoneRecovered();
                phoneRinger?.Deactivate();
                SchoolRunController.Instance.Recover(0);
                return;
            }
            HudController.Instance?.SetObjective("CONFISCATED!\nYou have your phone. Get back to the window\nbefore it rings...");
            HudController.Instance?.SetStatus("Got it. Now get out before it rings.", 3f);
            HudController.Instance?.SetPhoneState(HudController.PhoneState.Idle, 999f);
            if (officeMission != null)
            {
                officeMission.PhoneRecovered();
                HudController.Instance?.SetStatus("Got it. Back to Year 6 before anyone notices.", 3f);
            }
        }

        AudioSource caughtAudio;
        void PlayCaughtSound()
        {
            if(caughtAudio==null)
            {
                caughtAudio=SchoolAudio.Create(gameObject);caughtAudio.playOnAwake=false;
                caughtAudio.loop=false;caughtAudio.spatialBlend=0;caughtAudio.volume=.8f;
                caughtAudio.clip=Resources.Load<AudioClip>("Audio/PlayerCaught");
            }
            if(caughtAudio.clip!=null)caughtAudio.Play();
        }

        public void Caught(CaretakerAI captor = null)
        {
            if (Current != State.Playing) return;
            RcCarDriver.Abort();
            lockerUI?.Close();
            if (captor != null && (captor == caretaker || captor == SchoolRunController.Instance?.caretaker))
            {
                caretakerEndedRun = true;
                Current = State.Caught;
                EndingUnlocks.Unlock(EndingUnlocks.Ending.Caught);
                retryAvailableAt = Time.unscaledTime + CaretakerCatchScare.Duration;
                SchoolRunController.Instance?.PauseStaff();
                schoolPeriod?.StopAllCoroutines();
                EndRound();
                if(!CaretakerCatchScare.Play(captor))PlayCaughtSound();
                HudController.Instance?.SetStatus(null);
                HudController.Instance?.SetObjective("RUN ENDED");
                int count = SchoolRunController.Instance != null ? SchoolRunController.Instance.Count : 0;
                PrepareTimedResultsLayout();
                HudController.Instance?.ShowOverlay("CAUGHT!", "The caretaker caught you.\nBelongings recovered: " + count + " / 5\n" + (SchoolRunController.Instance?.Timing.Result(false) ?? "") + ChatReport() + Keys("\n\nR / Enter: retry from the classroom   M: title / game modes"));
                bool portrait=CaretakerCaughtResults.Show(HudController.Instance);
                if (endMenu != null) endMenu.Show(portrait, retryAvailableAt);
                ScheduleCredits();
                return;
            }
            if (detention != null && detention.Ready)
            {
                SchoolRunController.Instance?.PenalizeCatch();
                SchoolRunController.Instance?.PauseStaff();
                Current = State.Detention;
                caretaker?.Freeze();
                phoneRinger?.Deactivate();
                if (interactor.HeldBall != null) interactor.HeldBall.Throw(Vector3.zero);
                if (SchoolRunController.Instance == null && (PhoneCollected || interactor.HasPhone))
                {
                    PhoneCollected = false;
                    interactor.HasPhone = false;
                    interactor.GetComponent<PlayerInventory>()?.RemoveCarriedPhone();
                    detention.phonePickup.ReturnToOffice();
                    officeMission?.PhoneConfiscated();
                }
                detention.Begin(interactor, player);
                PlayCaughtSound();
                return;
            }
            Current = State.Caught;
            EndRound();
            PlayCaughtSound();
            HudController.Instance?.ShowOverlay("CAUGHT!", "\"That belongs in my office.\"\n\nPress R to try again");
        }

        public void FinishDetention()
        {
            if (Current != State.Detention) return;
            Current = State.Playing;
            officeMission?.RefreshObjective();
            caretaker?.ResumeAfterDetention(8f);
            SchoolRunController.Instance?.ResumeStaff();

        }

        public void SetPhoneLocation(bool carried, bool stored)
        {
            bool wasCarried=PhoneCollected;
            PhoneCollected=carried;interactor.HasPhone=carried;
            if(!carried)phoneRinger?.Deactivate();
            if(stored)officeMission?.PhoneStored();
            else if(carried)officeMission?.PhoneRecovered();
        }

        public void Win()
        {
            if(schoolPeriod!=null)return;
            if (Current != State.Playing) return;
            if (officeMission != null && !officeMission.ReadyToFinish) return;
            Current = State.Won;
            EndRound();
            var schoolBells=Object.FindFirstObjectByType<SchoolBellSystem>();
            if(officeMission!=null && schoolBells!=null)schoolBells.Ring();
            else TempAudio.PlayAt(TempAudio.Win, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 0.8f);
            HudController.Instance?.ShowOverlay("LEGGED IT!", "You got your phone back and escaped.\n\nPress R to play again");
            if (officeMission != null)
                HudController.Instance?.ShowOverlay("BACK IN CLASS", "Phone hidden. Book open. Act normal.\nYou made it back before the lesson began.\n\nPress R to play again");
        }

        const long SpeedEscapeMs = 150000; // under 2:30 - a practiced, no-wasted-moves run
        const int EasterEggDecoysUsed = 3; // every wind-up toy you could carry, all wound and left behind
        static AudioClip quackVictoryClip, noDucksVictoryClip;
        public void CompleteSchoolRun(string report)
        {
            if (!IsPlaying || SchoolRunController.Instance == null || !SchoolRunController.Instance.ReadyToEscape) return;
            var timing = SchoolRunController.Instance.Timing;
            report += "\n" + timing.Result(true);
            long ms = timing.Milliseconds;
            Current = State.Won; EndRound();
            HudController.Instance?.SetObjective("ALL FIVE RECOVERED");
            PrepareTimedResultsLayout();
            string title, flavour;
            if (ClockworkDecoy.TotalDeployedThisRun >= EasterEggDecoysUsed)
            {
                title = "QUACK ESCAPE!";
                flavour = "SECRET ENDING UNLOCKED\nEvery wind-up duck in the building, wound and abandoned behind you.\nYou earned this one by using every single duck.";
                EndingUnlocks.Unlock(EndingUnlocks.Ending.QuackEscape);
                if (quackVictoryClip == null) quackVictoryClip = Resources.Load<AudioClip>("Audio/ThreeLittleDucks");
                if (quackVictoryClip != null) TempAudio.PlayAt(quackVictoryClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 1f);
            }
            else if (ms <= SpeedEscapeMs)
            {
                title = "SPEED DEMON!";
                flavour = "Out the door before the ink dried on his detention slip.";
                EndingUnlocks.Unlock(EndingUnlocks.Ending.FastRun);
            }
            else if (ClockworkDecoy.TotalDeployedThisRun == 0)
            {
                title = "LEGGED IT!";
                flavour = "NO DUCKS WERE HARMED IN THE MAKING OF THIS ESCAPE.\n(They weren't even wound up. Frankly, they're a little offended.)";
                EndingUnlocks.Unlock(EndingUnlocks.Ending.Completed);
                if (noDucksVictoryClip == null) noDucksVictoryClip = Resources.Load<AudioClip>("Audio/QuackQuack");
                if (noDucksVictoryClip != null) TempAudio.PlayAt(noDucksVictoryClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 1f);
            }
            else
            {
                title = "LEGGED IT!";
                flavour = "You got your phone back and escaped.";
                EndingUnlocks.Unlock(EndingUnlocks.Ending.Completed);
            }
            if (SchoolGameMode.Dark) EndingUnlocks.Unlock(EndingUnlocks.Ending.DarkEscape);
            HudController.Instance?.ShowOverlay(title, flavour + "\n" + report + ChatReport() + Keys("\n\nR: retry   M: title / game modes")+"\n"+(SchoolGameMode.Dark?"DARK MODE COMPLETE":"DARK MODE UNLOCKED - select it on the title screen."));
            // After the time is frozen and the escape validated: exactly one upload per win. Caught runs never reach here.
            var hud = HudController.Instance;
            var board = hud != null && hud.overlay != null ? SteamLeaderboardView.Show(hud.overlay.transform, hud.overlayBody) : null;
            if (!DemoBuild.On && endMenu != null && hud != null)
            {
                // Make room for the button row along the foot of the screen.
                if (board != null) ((RectTransform)board.transform).anchoredPosition = new Vector2(0, 108);
                if (hud.overlayBody != null) { var b = hud.overlayBody; b.rectTransform.anchoredPosition = new Vector2(0, 0); b.rectTransform.sizeDelta = new Vector2(1400, 320); b.resizeTextForBestFit = true; b.resizeTextMinSize = 18; b.resizeTextMaxSize = b.fontSize; }
                endMenu.Show(false, Time.unscaledTime);
            }
            SteamLeaderboard.Submit(timing.Category, ms);
            ScheduleCredits();
        }

        /// <summary>The secret ending: the satchel is back on its desk in the reflection room (<see cref="SatchelReturn"/>). No time, no leaderboard.</summary>
        public void CompleteRemembered()
        {
            if (!IsPlaying || SchoolRunController.Instance == null) return;
            SchoolRunController.Instance.PauseStaff();
            Current = State.Won; EndRound();
            EndingUnlocks.Unlock(EndingUnlocks.Ending.Remembered);
            HudController.Instance?.SetObjective("REMEMBERED");
            HudController.Instance?.ShowOverlay("REMEMBERED", "SECRET ENDING UNLOCKED\nYou came for five things that were yours.\nYou gave back the one that wasn't.\n\n" + SatchelReturn.Name + ". Class of 1986." + ChatReport() + Keys("\n\nR: retry   M: title / game modes"));
            if (!DemoBuild.On && endMenu != null) endMenu.Show(false, Time.unscaledTime);
            ScheduleCredits();
        }

        /// <summary>Demo builds stop here after <see cref="DemoBuild.ItemCap"/> belongings: W opens the Steam page, R retries, M title.</summary>
        public void EndDemo()
        {
            if (!IsPlaying || SchoolRunController.Instance == null) return;
            SchoolRunController.Instance.PauseStaff();
            Current = State.Won; EndRound();
            HudController.Instance?.SetObjective("END OF THE DEMO");
            HudController.Instance?.ShowOverlay("TO BE CONTINUED...", "Three more belongings. Two staff hunting you. One way out.\nThe full game also has Dark Mode, four endings and Steam leaderboards."+ChatReport()+"\n\nW: wishlist CONFISCATED! on Steam\nR: retry   M: title");
        }

        void EndRound()
        {
            lockerUI?.Close();
            if (player != null) player.enabled = false;
            if (interactor != null) interactor.InputLocked = true;
            if (caretaker != null) caretaker.Freeze();
            if (phoneRinger != null) phoneRinger.Deactivate();
            HudController.Instance?.SetPrompt(null);
            HudController.Instance?.SetHoldProgress(-1f);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void PrepareTimedResultsLayout()
        {
            var hud=HudController.Instance;if(hud==null)return;
            if(hud.overlayTitle!=null)hud.overlayTitle.rectTransform.anchoredPosition=new Vector2(0,240);
            if(hud.overlayBody!=null){hud.overlayBody.rectTransform.anchoredPosition=new Vector2(0,-30);hud.overlayBody.rectTransform.sizeDelta=new Vector2(1400,440);}
        }

        System.Collections.IEnumerator BeginChaseRetry()
        {
            // Let scene components initialize before replacing the classroom introduction.
            yield return null;
            BeginSchoolDay();
            schoolPeriod.PrepareChaseRetry();
            SchoolRunController.Instance.PrepareChaseRetry();
            GetComponent<DarkModeController>()?.PrepareRetry();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void Restart()
        {
            if(SceneFader.Busy)return;
            retryChase = caretakerEndedRun || (Current == State.Won && SchoolRunController.Instance != null);
            ComicDialogue.Cancel();
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
            SceneFader.Load(scene.buildIndex >= 0 ? scene.buildIndex : 0);
        }
        /// <summary>From the pause menu: straight back into a fresh chase from the classroom, skipping the title and the lesson.</summary>
        public void RestartRun(){if(SceneFader.Busy)return;Restart();retryChase=SchoolRunController.Instance!=null;}
        public void ReturnToTitle()
        {
            if(SceneFader.Busy)return;
            retryChase=false;SchoolGameMode.Select(false);ComicDialogue.Cancel();Time.timeScale=1;
            SceneFader.Load(SceneManager.GetActiveScene().path);
        }
    }
}
