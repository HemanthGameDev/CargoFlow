using System.Collections.Generic;
using CargoFlow.Gameplay.UI;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// Turns what already happens in Plan and Run into feel: a sound, a pop or a puff for every planning action, a
    /// spin-up when the belts start, a puff as a source releases a parcel, a chime and sparks as a receiver takes one in,
    /// confetti, a soft camera push and a star card for a win, a gentle shake and tone for a failure. It only listens to
    /// PlanSession and RunController events and reads their state; it never changes the plan or the run.
    /// </summary>
    public sealed class GameFeelDirector : MonoBehaviour
    {
        private static readonly Color Gold = new Color32(0xF2, 0xB8, 0x3A, 0xFF);
        private static readonly Color EmptyStar = new Color32(0xB9, 0xB1, 0xA2, 0xFF);
        // the workshop palette: a kraft card, paper ink on wood and green, marker-brown ink on kraft
        private static readonly Color CardCream = CozySkin.Paper;
        private static readonly Color DeepTeal = CozySkin.Marker;
        private static readonly Color Teal = CozySkin.WoodDark;

        private PlanSession _session;
        private RunController _run;
        private PlanBoardView _view;
        private PlanHud _hud;
        private FeelAudio _audio;
        private FeelParticles _particles;
        private CameraJuice _camera;
        private float _floor;

        private PlanAction? _pendingAction;
        private GridPos? _pendingCell;
        private PlanResult _pendingResult;

        private PlayMode _mode = PlayMode.Plan;
        private bool _resultShown;
        private int _failedRuns;
        private float _planSeconds;
        private int _fallStage; // 0 nothing falling, 1 tipped, 2 landed
        private readonly HashSet<GridPos> _travelled = new HashSet<GridPos>();
        private readonly HashSet<string> _arrived = new HashSet<string>();
        private readonly HashSet<string> _waiting = new HashSet<string>();
        private readonly List<ShownParcel> _shown = new List<ShownParcel>();
        private readonly Dictionary<string, string> _typeOf = new Dictionary<string, string>();

        private RectTransform _card;
        private Image[] _stars;
        private Text[] _starLabels;
        private Text _cardTitle, _best, _scoreText, _mistakesText;
        private LedgerStrip _ledger;

        /// <summary>Runs of this level that failed since it was opened: the attempt's mistakes.</summary>
        public int FailedRuns => _failedRuns;
        /// <summary>Seconds spent planning since the level was opened (focused app, Plan mode only).</summary>
        public float PlanSeconds => _planSeconds;
        /// <summary>The score of the last win shown, or null before one.</summary>
        public ScoreBreakdown? LastScore { get; private set; }
        /// <summary>The coins the last win paid (0 for a replay that earned no new star).</summary>
        public int LastCoins { get; private set; }
        private Image _soundIcon;
        private Text _soundLabel;

        public static GameFeelDirector Attach(PlanSession session, RunController run, PlanBoardView view, PlanHud hud, Camera camera)
        {
            var go = new GameObject("GameFeel");
            var director = go.AddComponent<GameFeelDirector>();
            director._session = session;
            director._run = run;
            director._view = view;
            director._hud = hud;
            director._floor = view.FloorHeight;
            director._audio = FeelAudio.Create(go.transform);
            director._particles = FeelParticles.Create(go.transform);
            director._camera = camera.GetComponent<CameraJuice>() ?? camera.gameObject.AddComponent<CameraJuice>();

            // the view and the HUD subscribed first, so by the time Changed reaches here the belts have been rebuilt
            session.Acted += director.OnActed;
            session.Changed += director.OnPlanChanged;
            run.Changed += director.OnRunChanged;
            run.Presented += director.OnPresented;
            director.HookButtons();
            director.BuildCard();
            director.BuildSoundToggle();
            director.BuildMenuButton();
            director.BuildSettingsButton();
            director.BuildCoinPurse();
            CozyAtmosphere.Create(go.transform, camera, director.BoardBounds());
            return director;
        }

        private void OnDestroy()
        {
            if (_session != null)
            {
                _session.Acted -= OnActed;
                _session.Changed -= OnPlanChanged;
            }
            if (_run != null)
            {
                _run.Changed -= OnRunChanged;
                _run.Presented -= OnPresented;
            }
        }

        // ---------- Plan ----------

        private void OnActed(PlanAction action, GridPos? cell, PlanResult result)
        {
            // the plan has changed but the board is not redrawn yet: pieces that left the plan still stand, so lift copies off
            if ((action == PlanAction.Remove || action == PlanAction.Undo || action == PlanAction.Reset) && result == PlanResult.Ok)
                LiftRemovedPieces();
            _pendingAction = action;
            _pendingCell = cell;
            _pendingResult = result;
        }

        private void OnPlanChanged()
        {
            if (!_pendingAction.HasValue) return;
            PlanAction action = _pendingAction.Value;
            GridPos? cell = _pendingCell;
            bool ok = _pendingResult == PlanResult.Ok;
            _pendingAction = null;

            Transform piece = cell.HasValue ? _view.PieceObject(cell.Value) : null;
            switch (action)
            {
                case PlanAction.Place:
                    if (FeelSettings.ReducedMotion)
                    {
                        _audio.Play(Sfx.Place, 0.9f);
                        FeelTweens.PopIn(piece, 0.85f, 0.2f);
                        break;
                    }
                    // set down from above, along the camera's line of sight: it is lowered onto its cell, turns square
                    // and lands with a thock, a puff of dust and a few warm glints
                    _audio.Play(Sfx.Whoosh, 0.35f, 1.25f);
                    GridPos landing = cell ?? default(GridPos);
                    FeelTweens.SetDown(piece, _camera.transform.position, 1.7f, 0.34f, () =>
                    {
                        _audio.Play(Sfx.Place, 0.95f);
                        if (!cell.HasValue) return;
                        _particles.Dust(CellWorld(landing));
                        _particles.Glints(CellWorld(landing));
                    });
                    break;
                case PlanAction.RotatePiece:
                    if (ok)
                    {
                        _audio.Play(Sfx.Rotate);
                        FeelTweens.PunchScale(piece, 0.1f, 0.3f);
                    }
                    else _audio.Play(Sfx.Refused, 0.7f);
                    break;
                case PlanAction.RotateTool:
                    _audio.Play(ok ? Sfx.Rotate : Sfx.Refused, 0.6f);
                    break;
                case PlanAction.Remove:
                case PlanAction.Undo:
                    _audio.Play(ok ? Sfx.Remove : Sfx.Refused, ok ? 0.85f : 0.6f);
                    break;
                case PlanAction.Reset:
                    if (ok) _audio.Play(Sfx.Remove, 0.9f, 0.8f);
                    break;
                case PlanAction.Sort:
                    if (ok)
                    {
                        _audio.Play(Sfx.Rotate, 0.9f, 1.15f);
                        FeelTweens.PunchScale(piece, 0.08f, 0.28f);
                    }
                    else _audio.Play(Sfx.Refused, 0.7f);
                    break;
                case PlanAction.Select:
                    _audio.Play(Sfx.Select, 0.8f);
                    FeelTweens.PunchScale(piece, 0.07f, 0.25f);
                    break;
                case PlanAction.TapRefused:
                    // off the board or no tool: the status line says why; a refusal on the board gets a soft "no"
                    if (_pendingResult != PlanResult.OutOfBounds) _audio.Play(Sfx.Refused, 0.7f);
                    break;
            }
        }

        private void LiftRemovedPieces()
        {
            Transform root = _view.PieceRoot;
            if (root == null || FeelSettings.ReducedMotion) return;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform piece = root.GetChild(i);
                string[] parts = piece.name.Split('_'); // Belt_x_y
                if (parts.Length != 3 || !int.TryParse(parts[1], out int x) || !int.TryParse(parts[2], out int y)) continue;
                if (_session.Plan.GetPiece(new GridPos(x, y)) == null) FeelTweens.LiftAway(piece);
            }
        }

        private Vector3 CellWorld(GridPos cell)
        {
            GridMapper.CellCenter(cell, out float x, out float z);
            return new Vector3(x, _floor, z);
        }

        // ---------- Run ----------

        private void OnRunChanged()
        {
            if (_run.Mode != _mode)
            {
                _mode = _run.Mode;
                if (_mode == PlayMode.Run) BeginRun();
                else EndRun();
            }

            if (_run.ResultVisible && !_resultShown)
            {
                _resultShown = true;
                CheckArrivals(); // the last parcel's chime comes before the fanfare
                if (_run.Session.State == RunState.Won) Celebrate();
                else Regret();
            }
            else if (!_run.ResultVisible && _resultShown)
            {
                _resultShown = false;
                HideCard();
            }
        }

        private void BeginRun()
        {
            _audio.Play(Sfx.RunStart, 0.8f);
            _audio.SetRunning(true);
            _travelled.Clear();
            _arrived.Clear();
            _waiting.Clear();
            _typeOf.Clear();
            foreach (ParcelState p in _run.Session.CurrentState.Parcels)
            {
                _typeOf[p.Id] = p.PackageTypeId;
                if (p.Queued) _waiting.Add(p.Id);
                else if (!p.Delivered) _travelled.Add(p.Position);
            }
        }

        private void EndRun()
        {
            _audio.SetRunning(false);
            if (!_resultShown) _audio.Play(Sfx.RunStop, 0.6f);
            HideCard();
        }

        private void OnPresented()
        {
            if (_run.Mode != PlayMode.Run || _run.Session == null) return;
            CheckFall();
            foreach (ParcelState p in _run.Session.CurrentState.Parcels)
            {
                if (!p.Queued && !p.Delivered) _travelled.Add(p.Position);
                if (p.Delivered) _travelled.Add(p.Position);
                if (!p.Queued && _waiting.Remove(p.Id)) _audio.Play(Sfx.Release, 0.7f);
            }
            CheckArrivals();
        }

        // A parcel tipping off the belt: air as it tips, then a thud, dust and cardboard bits as it hits the floor.
        private void CheckFall()
        {
            ParcelDrop drop = _run.Drop;
            if (drop == null)
            {
                _fallStage = 0;
                return;
            }
            float time = _run.DropTime;
            if (_fallStage == 0 && time >= drop.TipsAt)
            {
                _fallStage = 1;
                _audio.Play(Sfx.Whoosh, 0.45f, 0.85f);
            }
            if (_fallStage == 1 && time >= drop.LandsAt)
            {
                _fallStage = 2;
                Transform parcel = _run.DroppedParcel;
                Vector3 at = parcel != null ? parcel.position : BoardBounds().center;
                _audio.Play(Sfx.Place, 1f, 0.62f);
                if (!FeelSettings.ReducedMotion)
                {
                    _particles.Impact(at, ColourOf(_run.DroppedParcelId ?? string.Empty));
                    _camera.Shake(0.3f);
                }
            }
        }

        // A delivered parcel has arrived once no move of it is being drawn any more.
        private void CheckArrivals()
        {
            _run.CollectShownParcels(_shown);
            foreach (ShownParcel parcel in _shown)
            {
                if (!parcel.Delivered || parcel.LeavingCell.HasValue || _arrived.Contains(parcel.Id)) continue;
                _arrived.Add(parcel.Id);
                Vector3 at = parcel.Bounds.size.sqrMagnitude > 0f ? parcel.Bounds.center : CellWorld(parcel.Cell) + Vector3.up * 0.3f;
                _audio.Play(Sfx.Deliver, 0.85f, 1f + 0.06f * (_arrived.Count - 1)); // each delivery a step brighter
                _particles.Sparks(at, ColourOf(parcel.Id));
            }
        }

        private Color ColourOf(string parcelId)
        {
            if (_typeOf.TryGetValue(parcelId, out string type) && type != null)
            {
                PackageType known = PackageCatalogue.Standard.Find(type);
                if (known != null) return known.Colour;
            }
            return Teal;
        }

        private void Celebrate()
        {
            RunRating rating = RunRating.Rate(true, _failedRuns, _session.Plan, _travelled);
            string levelId = _run.Level != null ? _run.Level.Id : null;
            int before = levelId != null ? RatingStore.Best(levelId) : 0;
            bool newBest = levelId != null && RatingStore.Record(levelId, rating.Stars) && before > 0;
            // coins: the first clear and each star better than before, paid once
            int coins = levelId != null ? Economy.CoinRewards.ForStars(before, rating.Stars) : 0;
            if (coins > 0) Economy.Wallet.Add(coins);
            LastCoins = coins;
            // the wallet is paid at once (nothing is lost if the app closes); the purse catches up as the coins land
            if (_purse != null) _purse.Show(Economy.Wallet.Balance - coins);
            if (levelId != null) Economy.StoreServices.Pacing.NoteWin();
            DeliveryLedger ledger = _run.Session.Ledger;
            ScoreBreakdown score = ScoreRules.Score(ledger, _failedRuns, RunRating.UnplacedPieces(_session.Plan));
            LastScore = score;
            int bestScoreBefore = levelId != null ? ScoreStore.BestScore(levelId) : 0;
            bool newBestScore = levelId != null && ScoreStore.Record(levelId, score.Total, _failedRuns, _planSeconds) && bestScoreBefore > 0;
            newBest |= newBestScore;

            _audio.Play(Sfx.Win, 0.9f, 1f, 0f);
            _camera.PushIn(2.2f, 1.4f);
            // Keep a gentle, low-motion win cue visible for players who enabled Calm Motion.
            bool calmMotion = FeelSettings.ReducedMotion;
            _particles.ConfettiOver(BoardBounds(), calmMotion ? 48 : 160, calmMotion ? 0.2f : 1f);
            if (!calmMotion) FireReceiverCannons();
            ShowCard(rating, newBest, score, ledger, coins);
        }

        /// <summary>
        /// Party poppers from both sides of every receiver: two volleys, left then right, shot up and outwards beside the
        /// opening the parcels came in by.
        /// </summary>
        private void FireReceiverCannons()
        {
            foreach (DockConfig dock in _session.Plan.Setup.Docks)
            {
                Vector3 centre = CellWorld(dock.Position) + Vector3.up * 0.55f;
                for (int side = 0; side < 2; side++)
                {
                    var across = (Side)(((int)dock.Entry + (side == 0 ? 1 : 3)) & 3);
                    Vector3 outwards = CellWorld(dock.Position.Step(across)) - CellWorld(dock.Position);
                    outwards.y = 0f;
                    if (outwards.sqrMagnitude > 0f) outwards.Normalize();
                    Vector3 mouth = centre + outwards * 0.45f;
                    Vector3 aim = outwards * 0.55f + Vector3.up;
                    for (int volley = 0; volley < 2; volley++)
                    {
                        float delay = volley * 0.45f + side * 0.12f;
                        FeelTweens.Run(this, 0.01f, t => { }, delay, () =>
                        {
                            if (_particles == null) return;
                            _particles.ConfettiCannon(mouth, aim);
                            _audio.Play(Sfx.Release, 0.45f, 1.35f + Random.Range(-0.08f, 0.08f), 0f);
                        });
                    }
                }
            }
        }

        private void Regret()
        {
            _failedRuns++;
            _audio.Play(Sfx.Fail, 0.75f, 1f, 0f);
            _camera.Shake(0.55f);
        }

        private Bounds BoardBounds()
        {
            PlanSetup setup = _session.Plan.Setup;
            Vector3 min = CellWorld(new GridPos(0, 0)) - new Vector3(0.5f, 0f, 0.5f);
            Vector3 max = CellWorld(new GridPos(setup.Width - 1, setup.Height - 1)) + new Vector3(0.5f, 0f, 0.5f);
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return bounds;
        }

        // ---------- HUD ----------

        private void HookButtons()
        {
            if (_hud == null) return;
            foreach (Button button in _hud.GetComponentsInChildren<Button>(true))
            {
                Button b = button;
                b.onClick.AddListener(() =>
                {
                    _audio.Play(Sfx.UiTap, 0.7f);
                    FeelTweens.PunchScale(b.transform, 0.07f, 0.22f);
                });
            }
        }

        private RectTransform SafeArea()
        {
            if (_hud == null) return null;
            Transform safe = _hud.transform.Find("SafeArea");
            return safe as RectTransform;
        }

        private void BuildCard()
        {
            RectTransform safe = SafeArea();
            if (safe == null) return;
            _card = NewRect("WinCard", safe);
            _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);
            var background = _card.gameObject.AddComponent<Image>();
            background.sprite = CozySkin.Panel;
            background.type = Image.Type.Sliced;
            background.color = CozySkin.KraftLight;
            background.raycastTarget = false;
            var outline = _card.gameObject.AddComponent<Shadow>();
            outline.effectColor = new Color(DeepTeal.r, DeepTeal.g, DeepTeal.b, 0.3f);
            outline.effectDistance = new Vector2(0f, -12f);
            CozySkin.AddStitch(_card, new Color(Teal.r, Teal.g, Teal.b, 0.35f), 12f);

            // sun rays turning slowly behind the stars
            _rays = CozySkin.AddImage(_card, "Rays", CozySkin.Rays, new Color(Gold.r, Gold.g, Gold.b, 0.55f),
                new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f));
            _rays.rectTransform.sizeDelta = new Vector2(520f, 520f);

            // the title on a ribbon across the card's top edge
            Image ribbon = CozySkin.AddImage(_card, "Ribbon", CozySkin.Ribbon, CozySkin.Wood, new Vector2(0.1f, 0.84f), new Vector2(0.9f, 1.06f));
            ribbon.type = Image.Type.Sliced;
            ribbon.preserveAspect = false;
            var ribbonShadow = ribbon.gameObject.AddComponent<Shadow>();
            ribbonShadow.effectColor = new Color(0f, 0f, 0f, 0.18f);
            ribbonShadow.effectDistance = new Vector2(0f, -5f);
            _cardTitle = AddText(ribbon.rectTransform, "Title", "LEVEL CLEAR!", 52, FontStyle.Bold, CardCream, new Vector2(0.08f, 0.1f), new Vector2(0.92f, 1f));
            _stars = new Image[3];
            _starLabels = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                float x0 = 0.05f + i * 0.31f;
                RectTransform slot = NewRect("Star" + i, _card);
                slot.anchorMin = new Vector2(x0 + 0.06f, 0.52f);
                slot.anchorMax = new Vector2(x0 + 0.23f, 0.82f);
                slot.offsetMin = slot.offsetMax = Vector2.zero;
                var star = slot.gameObject.AddComponent<Image>();
                star.sprite = FeelSprites.Star;
                star.preserveAspect = true;
                star.raycastTarget = false;
                var rim = slot.gameObject.AddComponent<Shadow>();
                rim.effectColor = new Color(0.55f, 0.33f, 0.05f, 0.45f);
                rim.effectDistance = new Vector2(0f, -4f);
                _stars[i] = star;
                _starLabels[i] = AddText(_card, "StarLabel" + i, RunRating.Label(i), 24, FontStyle.Bold, Teal,
                    new Vector2(x0, 0.43f), new Vector2(x0 + 0.29f, 0.52f));
            }

            // the score and the attempt's mistakes, then one chip per parcel from the delivery ledger
            _scoreText = AddText(_card, "Score", string.Empty, 36, FontStyle.Bold, DeepTeal, new Vector2(0.06f, 0.33f), new Vector2(0.58f, 0.43f));
            _scoreText.alignment = TextAnchor.MiddleLeft;
            _mistakesText = AddText(_card, "Mistakes", string.Empty, 28, FontStyle.Bold, Teal, new Vector2(0.58f, 0.33f), new Vector2(0.94f, 0.43f));
            _mistakesText.alignment = TextAnchor.MiddleRight;
            _ledger = LedgerStrip.Create(_card, "Ledger", new Vector2(0.06f, 0.205f), new Vector2(0.94f, 0.325f));

            // what to do next: the next level (or the map after the last one), and the map
            _next = AddCardButton("NextButton", new Vector2(0.06f, 0.035f), new Vector2(0.72f, 0.19f), CozySkin.Go, CardCream, out _nextLabel);
            _next.onClick.AddListener(() => LeaveWon(GoNext));
            _nextGlow = _next.gameObject.AddComponent<GlowPulse>();
            _nextGlow.Init(CardCream);
            Text unused;
            Button levels = AddCardButton("LevelsButton", new Vector2(0.75f, 0.035f), new Vector2(0.94f, 0.19f), CozySkin.Wood, CardCream, out unused);
            unused.text = string.Empty;
            Image map = CozySkin.AddImage(unused.rectTransform, "Icon", CozySkin.Home, CardCream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            map.rectTransform.sizeDelta = new Vector2(48f, 48f);
            levels.onClick.AddListener(() => LeaveWon(HomeMenu.ReturnToLevels));

            // a gold sticker, slapped on at an angle; a Text cannot draw its own background, so it is a sibling under it
            var sticker = NewRect("Sticker", _card);
            sticker.anchorMin = new Vector2(0.70f, 0.80f);
            sticker.anchorMax = new Vector2(1.06f, 0.94f);
            sticker.offsetMin = new Vector2(-6f, -8f);
            sticker.offsetMax = new Vector2(6f, 8f);
            _best = AddText(_card, "NewBest", "NEW BEST!", 30, FontStyle.Bold, CardCream, new Vector2(0.70f, 0.80f), new Vector2(1.06f, 0.94f));
            var stickerImage = sticker.gameObject.AddComponent<Image>();
            stickerImage.sprite = CozySkin.Panel;
            stickerImage.type = Image.Type.Sliced;
            stickerImage.color = Gold;
            stickerImage.raycastTarget = false;
            _bestSticker = sticker;
            _best.transform.localRotation = Quaternion.Euler(0f, 0f, -10f);
            sticker.localRotation = _best.transform.localRotation;

            // the coins it paid, on a teal sticker slapped on the other corner
            _coinSticker = NewRect("CoinSticker", _card);
            _coinSticker.anchorMin = new Vector2(-0.16f, 0.68f); // off the card's left edge, clear of the ribbon and stars
            _coinSticker.anchorMax = new Vector2(0.10f, 0.80f);
            _coinSticker.offsetMin = new Vector2(-6f, -8f);
            _coinSticker.offsetMax = new Vector2(6f, 8f);
            var coinFace = _coinSticker.gameObject.AddComponent<Image>();
            coinFace.sprite = CozySkin.Panel;
            coinFace.type = Image.Type.Sliced;
            coinFace.color = Teal;
            coinFace.raycastTarget = false;
            Image coin = CozySkin.AddImage(_coinSticker, "Coin", CozySkin.Coin, Gold, new Vector2(0.06f, 0.1f), new Vector2(0.34f, 0.9f));
            coin.preserveAspect = true;
            coin.raycastTarget = false;
            _coinText = AddText(_coinSticker, "Amount", string.Empty, 34, FontStyle.Bold, CardCream, new Vector2(0.34f, 0f), new Vector2(0.96f, 1f));
            _coinSticker.localRotation = Quaternion.Euler(0f, 0f, 8f);

            _card.gameObject.SetActive(false);
        }

        private Image _rays;
        private Button _next;
        private Text _nextLabel;
        private GlowPulse _nextGlow;
        private RectTransform _bestSticker, _coinSticker;
        private Text _coinText;
        private CoinRewardPopup _coinPopup;
        private CoinPurse _purse;
        private int _cardCoins;

        /// <summary>The level's coin purse, top left under the round buttons.</summary>
        public CoinPurse Purse => _purse;

        /// <summary>True while the coin popup offers to double its coins for an ad.</summary>
        public bool OffersDoubleCoins => _coinPopup != null && _coinPopup.OffersDouble;

        /// <summary>The coin reward popup while it is open, or null.</summary>
        public CoinRewardPopup CoinPopup => _coinPopup;

        private void BuildCoinPurse()
        {
            RectTransform safe = SafeArea();
            if (safe == null) return;
            _purse = CoinPurse.Create(safe, Economy.Wallet.Balance);
            PlaceSoundToggle();
        }

        // Leaving a won level (NEXT LEVEL or the map): a natural break, so an ad may come first if one is due.
        private void LeaveWon(System.Action go)
        {
            if (_run.Level == null)
            {
                go();
                return;
            }
            int index = LevelCatalogue.IndexOf(_run.Level.Id);
            int chapter = index >= 0 ? LevelCatalogue.Levels[index].Chapter : 1;
            Economy.StoreServices.BetweenLevels(chapter, _run.Level.Lesson.HasValue, Time.realtimeSinceStartup, go);
        }

        private void FlyCoins(int amount, float delay, RectTransform from = null)
        {
            RectTransform safe = SafeArea();
            if (_purse == null || safe == null || amount <= 0) return;
            int landed = 0;
            CoinFlight.Fly(safe, from != null ? from : _coinSticker, _purse, amount, delay, i =>
            {
                _audio.Play(Sfx.Star, 0.32f, 1.5f + 0.06f * Mathf.Min(landed++, 10), 0f);
            }, () =>
            {
                if (_purse != null) _purse.Show(Economy.Wallet.Balance);
            });
        }

        // The coin popup over the win card: COLLECT, or x2 COINS for a rewarded ad (its own ad unit).
        private void OpenCoinPopup(int coins)
        {
            RectTransform safe = SafeArea();
            if (safe == null || coins <= 0) return;
            if (_coinPopup != null) Destroy(_coinPopup.gameObject);
            _audio.Play(Sfx.Deliver, 0.8f, 1.5f, 0f);
            _coinPopup = CoinRewardPopup.Open(safe, coins,
                () => Economy.StoreServices.CanOfferRewarded(Economy.RewardedOffer.DoubleCoins),
                WatchForDoubleCoins,
                (total, from) =>
                {
                    _coinPopup = null;
                    _coinText.text = "+" + total;
                    _coinSticker.gameObject.SetActive(true);
                    FeelTweens.PopIn(_coinSticker, 0.3f, 0.3f);
                    _audio.Play(Sfx.UiTap, 0.7f);
                    FlyCoins(total, 0.05f, from);
                });
        }

        // x2 COINS: the extra coins are paid only when the ad network confirms the reward.
        private void WatchForDoubleCoins(System.Action<bool> answer)
        {
            if (_cardCoins <= 0)
            {
                answer(false);
                return;
            }
            Economy.StoreServices.ShowRewarded(Economy.RewardedOffer.DoubleCoins, earned =>
            {
                if (this == null) return;
                if (earned)
                {
                    int extra = _cardCoins;
                    Economy.Wallet.Add(extra);
                    LastCoins += extra;
                    _cardCoins = 0;
                    _audio.Play(Sfx.Deliver, 0.8f, 1.7f, 0f);
                }
                answer(earned);
            });
        }

        private Button AddCardButton(string name, Vector2 min, Vector2 max, Color face, Color ink, out Text label)
        {
            RectTransform rect = NewRect(name, _card);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = face;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            label = AddText(rect, "Label", string.Empty, 40, FontStyle.Bold, ink, Vector2.zero, Vector2.one);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 20;
            label.resizeTextMaxSize = 40;
            CozySkin.StyleButton(image, label);
            button.onClick.AddListener(() =>
            {
                _audio.Play(Sfx.UiTap, 0.7f);
                FeelTweens.PunchScale(button.transform, 0.07f, 0.22f);
            });
            return button;
        }

        /// <summary>The level after this one, or null on the last level and on a test bench.</summary>
        private LevelCatalogue.Entry NextLevel => _run.Level != null ? LevelCatalogue.Next(_run.Level.Id) : null;

        private void GoNext()
        {
            LevelCatalogue.Entry next = NextLevel;
            if (next != null) SceneFlow.Load(next.Scene);
            else HomeMenu.ReturnToLevels();
        }

        private void ShowCard(RunRating rating, bool newBest, ScoreBreakdown score, DeliveryLedger ledger, int coins)
        {
            if (_card == null) return;
            bool wide = PlanHud.IsWide(Screen.width, Screen.height);
            // centred across the board area the HUD leaves free, raised over the back wall so the finished route and the
            // delivered parcel stay in view under it
            _card.sizeDelta = wide ? new Vector2(660f, 540f) : new Vector2(820f, 600f);
            _card.anchoredPosition = wide
                ? new Vector2(-PlanHud.ColumnWidth * 0.5f, 200f)
                : new Vector2(0f, (PlanHud.TrayHeight - PlanHud.CompactHeaderHeight) * 0.5f + 100f);
            _card.gameObject.SetActive(true);
            _best.gameObject.SetActive(false);
            _bestSticker.gameObject.SetActive(false);
            _coinSticker.gameObject.SetActive(false);
            if (_coinPopup != null) Destroy(_coinPopup.gameObject);
            _coinPopup = null;
            _cardCoins = coins;
            if (coins > 0)
            {
                // once the stars are in, the coins get their own popup (collect, or x2 for an ad)
                _coinText.text = "+" + coins;
                FeelTweens.Run(_coinSticker, 0.01f, t => { }, 0.35f + 3 * 0.28f + 0.35f, () => OpenCoinPopup(coins));
            }
            LevelCatalogue.Entry next = NextLevel;
            _nextLabel.text = next != null ? "NEXT LEVEL" : "ALL LEVELS";
            _nextGlow.On = true;
            _ledger.Show(ledger);
            _mistakesText.text = score.MistakeCount == 0 ? "NO MISTAKES" : score.MistakeCount == 1 ? "1 MISTAKE" : score.MistakeCount + " MISTAKES";
            _mistakesText.color = score.MistakeCount == 0 ? DeepTeal : CozySkin.Terracotta;
            int total = score.Total;
            _scoreText.text = ScoreLine(0);
            FeelTweens.Run(_scoreText, 0.8f, t => _scoreText.text = ScoreLine(Mathf.RoundToInt(total * Ease.OutCubic(t))),
                0.35f + 3 * 0.28f, () => _scoreText.text = ScoreLine(total));
            FeelTweens.PopIn(_card, 0.5f, 0.35f);
            FeelTweens.PopIn(_next.transform, 0.3f, 0.35f, 0.35f + 3 * 0.28f);

            const float first = 0.35f, gap = 0.28f;
            int earned = 0;
            for (int i = 0; i < 3; i++)
            {
                Image star = _stars[i];
                bool got = rating.Earned(i);
                star.color = got ? Gold : EmptyStar;
                _starLabels[i].color = got ? DeepTeal : EmptyStar;
                star.transform.localScale = Vector3.zero;
                float delay = first + i * gap;
                float pitch = 1f + 0.125f * earned;
                if (got) earned++;
                FeelTweens.Run(star, 0.3f, t =>
                {
                    float s = got ? Mathf.LerpUnclamped(0f, 1f, Ease.OutBack(t, 2.6f)) : Mathf.Lerp(0f, 0.8f, Ease.OutCubic(t));
                    star.transform.localScale = Vector3.one * s;
                }, delay);
                if (got) FeelTweens.Run(star, 0.01f, t => { }, delay, () => _audio.Play(Sfx.Star, 0.75f, pitch, 0f));
            }
            if (newBest)
            {
                float delay = first + 3 * gap;
                FeelTweens.Run(_best, 0.01f, t => { }, delay, () =>
                {
                    _best.gameObject.SetActive(true);
                    _bestSticker.gameObject.SetActive(true);
                    FeelTweens.PopIn(_best.transform, 0.3f, 0.3f);
                    FeelTweens.PopIn(_bestSticker, 0.3f, 0.3f);
                });
            }
        }

        /// <summary>The score as the card shows it, e.g. "SCORE 1,240".</summary>
        public static string ScoreLine(int points)
        {
            return "SCORE " + points.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        private void HideCard()
        {
            if (_card != null) _card.gameObject.SetActive(false);
        }

        private void BuildSoundToggle()
        {
            RectTransform safe = SafeArea();
            if (safe == null) return;
            RectTransform rect = NewRect("SoundToggle", safe);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(92f, 92f);
            _soundIcon = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = _soundIcon;
            _soundLabel = AddText(rect, "Label", string.Empty, 26, FontStyle.Bold, CardCream, Vector2.zero, Vector2.one);
            CozySkin.StyleRoundButton(_soundIcon, _soundLabel.rectTransform);
            _soundGlyph = CozySkin.AddImage(_soundLabel.rectTransform, "Icon", CozySkin.SoundOn, CardCream, new Vector2(0.22f, 0.22f), new Vector2(0.78f, 0.78f));
            _soundGlyph.raycastTarget = false;
            button.onClick.AddListener(() =>
            {
                FeelSettings.Muted = !FeelSettings.Muted;
                RefreshSoundToggle();
                _audio.Play(Sfx.UiTap, 0.7f);
                FeelTweens.PunchScale(rect, 0.12f, 0.25f);
            });
            RefreshSoundToggle();
            PlaceSoundToggle();
        }

        private void RefreshSoundToggle()
        {
            if (_soundIcon == null) return;
            bool muted = FeelSettings.Muted;
            _soundIcon.color = muted ? new Color(0.55f, 0.55f, 0.52f, 0.95f) : CozySkin.Wood;
            _soundLabel.text = string.Empty;
            if (_soundGlyph != null) _soundGlyph.sprite = muted ? CozySkin.SoundOff : CozySkin.SoundOn;
        }

        private Image _soundGlyph;
        private Vector2Int _toggleLaidOutFor;

        private void PlaceSoundToggle()
        {
            if (_soundIcon == null) return;
            var rect = (RectTransform)_soundIcon.transform;
            bool wide = PlanHud.IsWide(Screen.width, Screen.height);
            // wide: top-left corner of the screen; tall: just under the header on the left
            rect.anchoredPosition = wide ? new Vector2(24f, -24f) : new Vector2(24f, -(PlanHud.CompactHeaderHeight + 20f));
            if (_menu != null) _menu.anchoredPosition = rect.anchoredPosition + new Vector2(rect.sizeDelta.x + 18f, 0f);
            if (_gear != null) _gear.anchoredPosition = rect.anchoredPosition + new Vector2(2f * (rect.sizeDelta.x + 18f), 0f);
            if (_purse != null) ((RectTransform)_purse.transform).anchoredPosition = rect.anchoredPosition + new Vector2(0f, -(rect.sizeDelta.y + 16f));
            _toggleLaidOutFor = new Vector2Int(Screen.width, Screen.height);
        }

        private RectTransform _menu;

        // Back to the level map: a round house button beside the sound toggle.
        private void BuildMenuButton()
        {
            RectTransform safe = SafeArea();
            if (safe == null) return;
            _menu = NewRect("MenuButton", safe);
            _menu.anchorMin = _menu.anchorMax = new Vector2(0f, 1f);
            _menu.pivot = new Vector2(0f, 1f);
            _menu.sizeDelta = new Vector2(92f, 92f);
            var face = _menu.gameObject.AddComponent<Image>();
            face.color = CozySkin.Wood;
            var button = _menu.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            RectTransform content = NewRect("Face", _menu);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            CozySkin.StyleRoundButton(face, content);
            Image icon = CozySkin.AddImage(content, "Icon", CozySkin.Home, CardCream, new Vector2(0.24f, 0.24f), new Vector2(0.76f, 0.76f));
            icon.raycastTarget = false;
            button.onClick.AddListener(() =>
            {
                _audio.Play(Sfx.UiTap, 0.7f);
                FeelTweens.PunchScale(_menu, 0.12f, 0.25f);
                HomeMenu.ReturnToLevels();
            });
            PlaceSoundToggle();
        }

        private RectTransform _gear;

        // The gear: settings, and in a run the pause card. A running run is held while the card is open and goes on
        // when it closes (only if the card was what paused it).
        private void BuildSettingsButton()
        {
            RectTransform safe = SafeArea();
            if (safe == null) return;
            _gear = NewRect("SettingsButton", safe);
            _gear.anchorMin = _gear.anchorMax = new Vector2(0f, 1f);
            _gear.pivot = new Vector2(0f, 1f);
            _gear.sizeDelta = new Vector2(92f, 92f);
            var face = _gear.gameObject.AddComponent<Image>();
            face.color = CozySkin.Wood;
            var button = _gear.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            RectTransform content = NewRect("Face", _gear);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            CozySkin.StyleRoundButton(face, content);
            Image icon = CozySkin.AddImage(content, "Icon", CozySkin.Gear, CardCream, new Vector2(0.22f, 0.22f), new Vector2(0.78f, 0.78f));
            icon.raycastTarget = false;
            button.onClick.AddListener(OpenSettings);
            PlaceSoundToggle();
        }

        /// <summary>Opens the pause/settings card, holding a running run until it closes.</summary>
        public void OpenSettings()
        {
            if (UI.SettingsPanel.IsOpen) return;
            _audio.Play(Sfx.UiTap, 0.7f);
            if (_gear != null) FeelTweens.PunchScale(_gear, 0.12f, 0.25f);
            bool held = false;
            if (_run != null && _run.CanPause && !_run.IsPaused)
            {
                _run.TogglePause();
                held = true;
            }
            UI.SettingsPanel.Open(true, () =>
            {
                if (held && _run != null && _run.IsPaused) _run.TogglePause();
                RefreshSoundToggle();
            });
        }

        private void Update()
        {
            if (_mode == PlayMode.Plan && Application.isFocused) _planSeconds += Time.unscaledDeltaTime;
            if (_rays != null && _rays.isActiveAndEnabled && !FeelSettings.ReducedMotion)
                _rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 14f);
        }

        private void LateUpdate()
        {
            if (_toggleLaidOutFor.x != Screen.width || _toggleLaidOutFor.y != Screen.height) PlaceSoundToggle();
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static Text AddText(RectTransform parent, string name, string content, int size, FontStyle style,
            Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.gameObject.AddComponent<Text>();
            text.fontSize = size;
            CozySkin.StyleText(text, style == FontStyle.Bold);
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }
    }
}
