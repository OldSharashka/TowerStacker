using BigInteger = System.Numerics.BigInteger;
using System;
using System.Collections.Generic;
using TMPro;
using Tower.Core;
using UnityEngine;

namespace Tower.Unity.View
{
    /// <summary>
    /// 把纯逻辑的 TowerRun 接到球面视图上：拖拽落子、逐邻居跳分、回合高亮。
    /// 输入分流按「按下位置」分（文档 3.7.1）：托盘里拖数字，球面上转球，不靠长按猜。
    /// </summary>
    public sealed class GameLoop : MonoBehaviour
    {
        [Header("引用")]
        public PlanetMeshBuilder Planet;
        public PlanetSpin Spin;
        public Camera Cam;
        [SerializeField] private PlanetArtPresentation art;
        [SerializeField] private bool showStartMenu;
        [Tooltip("开始页使用空海 A 版，关闭时展示独立的街区布局")]
        [SerializeField] private bool emptySeaTitle;
        private HarborFraming _framing;

        private TowerAudio _audio;
        private bool _quitting;
        private bool _viewingPlanet;

        [Header("一局参数")]
        public ulong Seed = 20261110UL;
        public int TargetScore = 170;

        [Tooltip(">0 时开局自动放 N 个回合（只用于截图与调试），0 = 手动")]
        public int AutoPlayTurns;

        [Tooltip("调试用：把跳分飘字放慢，方便观察/截图")]
        public bool slowPopups;

        [Header("交互")]
        [Tooltip("从托盘拖出数字：位移超过这个像素就进入拖拽")]
        public float dragThresholdPx = 6f;

        [Tooltip("或者按住超过这个秒数也算进入拖拽（两个条件先到先算）")]
        public float dragHoldSeconds = 0.12f;

        [Tooltip("拖动/悬停可放置格的提示色")]
        public Color hoverColor = new Color(0.55f, 0.92f, 0.95f);

        [Header("跳分节奏")]
        [Tooltip("相邻格弹分间隔（文档 3.7.4 建议 0.05–0.15）")]
        [Range(0.03f, 0.2f)] public float popupInterval = 0.05f;

        private TowerRun _run;
        private BoardTopology _topology;
        private DiceTrayView _tray;
        private DragGhostView _ghost;
        private HudView _hud;
        private ResultPanelView _result;
        private DebugPanelView _debug;
        private NetView _net;
        private CardBarView _cardBar;
        private CardChoiceView _cardChoice;
        private CanvasGroup _gameUi;
        private GameMenuView _menu;
        private float? _timeScaleBeforeSettings;

        private enum PointerMode
        {
            None,
            SpherePress,
            DiePress,
            Dragging,
        }

        /// <summary>回合切换要等最后一次落子的飘字播完，这里记「什么时候才能切」。</summary>
        private enum PendingKind
        {
            None,
            NextTurn,
            Settle,
        }

        private PointerMode _mode;
        private Vector2 _pressPos;
        private Vector2 _lastMouse;
        private float _pressTime;
        private bool _sphereMoved;
        private int _dragDie = -1;
        private int _hoverCell = -1;
        private bool _hoverValid;
        private BigInteger _hoverScore;
        private string _previewDetail = string.Empty;
        private int _previewCell = -1;
        private int _dragScoreCell = -1;
        private int _dragScoreValue;

        private PendingKind _pendingKind;
        /// <summary>跳分结束前剩余的等待时间。</summary>
        private float _pendingRemaining;

        // 等飘字期间，HUD 还应该显示刚打完的那一回合（Core 已经切到下一回合了）
        private FaceId _lastFace;

        private readonly List<Floating> _floatings = new List<Floating>();
        private string _message = string.Empty;
        private float _messageUntil;

        private ScoreSequence _sequence;
        private bool _batchPlacement;
        private float PopupLife => slowPopups ? 2f : 0.42f;

        private sealed class Floating
        {
            public GameObject Go;
            public TextMeshPro Text;
            public Vector3 Origin;
            public float Start;
            public float Delay;
            public float Life = 0.8f;
            public Color BaseColor;
            public bool IsOrdinaryScore;
            public HudView.ScoreTag Tag;
            public float CueVolume;
            public float Lane;
        }

        private void Start()
        {
            if (Planet == null) Planet = FindObjectOfType<PlanetMeshBuilder>();
            if (Planet != null && Planet.Cells.Count == 0) Planet.Rebuild();   // 兜底：编辑模式没建过
            if (Spin == null) Spin = GetComponent<PlanetSpin>();
            if (Spin == null) Spin = gameObject.AddComponent<PlanetSpin>();   // 白盒期自动挂，省得手动配
            if (Cam == null) Cam = Camera.main;
            _framing = new HarborFraming(Cam, Planet, Spin);
            _audio = GetComponent<TowerAudio>();

            RectTransform uiRoot = UiFactory.EnsureUiRoot();
            if (uiRoot != null)
            {
                var gameUiRoot = UiFactory.CreateRect(uiRoot, "Game UI", Vector2.zero, Vector2.one,
                    new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                _gameUi = gameUiRoot.gameObject.AddComponent<CanvasGroup>();

                _tray = DiceTrayView.Create(gameUiRoot, art != null ? art.BuildingIcon : (Func<int, Sprite>)null);
                _tray.RerollClicked += OnRerollClicked;
                _ghost = DragGhostView.Create(gameUiRoot);
                _hud = HudView.Create(gameUiRoot);
                _result = ResultPanelView.Create(uiRoot);
                _result.ReviewClicked += ReviewBest;
                _result.ViewPlanetClicked += ViewPlanet;
                _result.RestartSameClicked += RestartSameSeed;
                _result.RestartNewClicked += RestartNewSeed;

                _debug = DebugPanelView.Create(uiRoot, () => _audio?.PlayUi(TowerAudioCue.ButtonClick));
                _debug.ForceDieClicked += OnDebugForceDie;
                _debug.SkipTurnClicked += OnDebugSkipTurn;
                _debug.FillBoardClicked += OnDebugFillBoard;
                _debug.ExportCsvClicked += OnDebugExportCsv;
                _debug.NewSeedClicked += OnDebugNewSeed;
                _debug.RestartClicked += OnDebugRestart;
                _debug.TransitionDelta += OnDebugTransitionDelta;
                _debug.PopupDelta += OnDebugPopupDelta;
                _debug.NetViewClicked += OnDebugToggleNet;

                _net = NetView.Create(uiRoot);

                _cardBar = CardBarView.Create(gameUiRoot);
                _cardChoice = CardChoiceView.Create(gameUiRoot);
                _cardChoice.CardPicked += OnCardPicked;

                _menu = new GameMenuView(uiRoot, StartFromMenu, () => SetSettingsOpen(true),
                    () => SetSettingsOpen(false), QuitGame, ReturnToResult, _audio);
                if (showStartMenu && AutoPlayTurns <= 0)
                {
                    gameUiRoot.gameObject.SetActive(false);
                    _menu.ShowTitle();
                    if (art != null)
                    {
                        if (!emptySeaTitle) _framing.Title();
                        art.ShowTitle(Cam, !emptySeaTitle);
                    }
                    _audio?.ShowTitle();
                    return;
                }
            }

            NewRun();

            if (AutoPlayTurns > 0) AutoPlay(AutoPlayTurns);
        }

        private void OnDestroy()
        {
            _framing?.Restore();
            if (_timeScaleBeforeSettings.HasValue) Time.timeScale = _timeScaleBeforeSettings.Value;
            if (_tray != null) _tray.RerollClicked -= OnRerollClicked;
            if (_result != null)
            {
                _result.ReviewClicked -= ReviewBest;
                _result.ViewPlanetClicked -= ViewPlanet;
                _result.RestartSameClicked -= RestartSameSeed;
                _result.RestartNewClicked -= RestartNewSeed;
            }
            if (_debug != null)
            {
                _debug.ForceDieClicked -= OnDebugForceDie;
                _debug.SkipTurnClicked -= OnDebugSkipTurn;
                _debug.FillBoardClicked -= OnDebugFillBoard;
                _debug.ExportCsvClicked -= OnDebugExportCsv;
                _debug.NewSeedClicked -= OnDebugNewSeed;
                _debug.RestartClicked -= OnDebugRestart;
                _debug.TransitionDelta -= OnDebugTransitionDelta;
                _debug.PopupDelta -= OnDebugPopupDelta;
                _debug.NetViewClicked -= OnDebugToggleNet;
            }
            if (_cardChoice != null)
            {
                _cardChoice.CardPicked -= OnCardPicked;
            }
            UnsubscribeRun();
        }

        private void UnsubscribeRun()
        {
            if (_run == null) return;
            _run.TurnStarted -= OnTurnStarted;
            _run.Placed -= OnPlaced;
            _run.RunFinished -= OnRunFinished;
        }

        private void StartFromMenu()
        {
            _audio?.PlayUi(TowerAudioCue.StartGame);
            NewRun();
        }

        public void NewRun()
        {
            _framing?.Restore(enterGame: true);
            SetSettingsOpen(false);
            _viewingPlanet = false;
            if (_gameUi) _gameUi.gameObject.SetActive(true);
            _menu?.ShowGame();
            UnsubscribeRun();
            CancelPointer();
            ClearHover();
            ClearFloating();
            _audio?.StartRun();
            _pendingKind = PendingKind.None;
            _pendingRemaining = 0f;
            _message = string.Empty;

            if (_result != null) _result.Hide();
            if (_cardChoice != null) _cardChoice.Hide();
            if (_hud != null)
            {
                _messageUntil = 0f;
                _hud.SetMessage(string.Empty);
            }

            _topology = BoardTopology.Build();
            var settings = new RunSettings { TargetScore = TargetScore, EnableCards = true };

            _run = new TowerRun(Seed, _topology, ScoringConfig.Default, settings);
            _run.TurnStarted += OnTurnStarted;
            _run.Placed += OnPlaced;
            _run.RunFinished += OnRunFinished;

            if (Planet != null) Planet.ResetAll();
            if (art != null) art.ResetArt(Seed);
            _run.Start();
        }

        /// <summary>结算面板：原种子重开。</summary>
        public void RestartSameSeed()
        {
            _audio?.PlayUi(TowerAudioCue.Restart);
            NewRun();
        }

        /// <summary>结算面板：换一个种子重开。</summary>
        public void RestartNewSeed()
        {
            Seed = (ulong)System.DateTime.Now.Ticks;
            RestartSameSeed();
        }

        private void SetSettingsOpen(bool open)
        {
            if (_menu == null || _timeScaleBeforeSettings.HasValue == open) return;

            if (open)
            {
                _hud?.CloseHelp();
                CancelPointer();
                ClearHover();
                _timeScaleBeforeSettings = Time.timeScale;
                Time.timeScale = 0f;
                _audio?.PauseGameplay(true);
                _audio?.PlayUi(TowerAudioCue.SettingsOpen);
            }
            else
            {
                Time.timeScale = _timeScaleBeforeSettings.Value;
                _timeScaleBeforeSettings = null;
                _audio?.PauseGameplay(false);
                _audio?.PlayUi(TowerAudioCue.SettingsClose);
                if (_audio) PlayerPrefs.Save();
            }

            _gameUi.blocksRaycasts = !open;
            _gameUi.interactable = !open;
            _menu.ShowSettings(open);
        }

        private void QuitGame()
        {
            if (_quitting) return;
            _quitting = true;
            _audio?.PlayUi(TowerAudioCue.ButtonClick);
            StartCoroutine(ExitAfterClick());
        }

        private System.Collections.IEnumerator ExitAfterClick()
        {
            if (_audio && _audio.EffectsVolume > 0f)
                yield return new WaitForSecondsRealtime(.1f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Update()
        {
            _framing?.Tick();
            if (_run == null || _quitting) return;
            if (_timeScaleBeforeSettings.HasValue)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) SetSettingsOpen(false);
                return;
            }

            if (_viewingPlanet)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) ReturnToResult();
                else HandlePointer();
                return;
            }

            TickPendingTurn();
            if (_result != null && _result.IsVisible)
            {
                if (Input.GetKeyDown(KeyCode.Space)) FinishResultIntro();
                HandleKeys();
                return;
            }
            HandlePointer();
            HandleKeys();
            AnimateFloating();
            UpdateHudText();
            UpdateCardChoice();
            if (art != null)
                art.UpdateRegionCue(Spin != null && Spin.IsTransitioning, _mode == PointerMode.Dragging);
        }

        /// <summary>转场结束后，如果这一回合该抽卡，就弹三选一（面板显示期间输入锁）。</summary>
        private void UpdateCardChoice()
        {
            if (_run == null || _cardChoice == null) return;

            // 已经选过（或调试自动选掉）就把面板收起来
            if (_cardChoice.IsVisible && !_run.HasPendingCardChoice)
            {
                _cardChoice.Hide();
                return;
            }

            if (!_run.HasPendingCardChoice || _cardChoice.IsVisible) return;
            if (_pendingKind != PendingKind.None || (Spin != null && Spin.IsTransitioning)) return;
            if (_result != null && _result.IsVisible) return;

            _cardChoice.Show(_run);
            _audio?.PlayUi(TowerAudioCue.CardOffer);
        }

        // ------------------------------------------------------------------
        // 输入：按下位置分流（文档 3.7.1）
        // ------------------------------------------------------------------

        private bool IsInputLocked()
        {
            return _pendingKind != PendingKind.None
                   || (Spin != null && Spin.IsTransitioning)
                   || (_result != null && _result.IsVisible)
                   || (_run != null && _run.HasPendingCardChoice);
        }

        private bool OverControls(Vector2 point) =>
            _hud?.Contains(point) == true || _menu?.IsOverSettingsButton(point) == true ||
            _cardBar?.Contains(point) == true;

        private void HandlePointer()
        {
            // 转场中、或"等飘字播完再进下一回合"的间隙：锁输入
            if (IsInputLocked())
            {
                if (_mode != PointerMode.None || _previewCell >= 0) CancelPointer();
                return;
            }

            Vector2 mouse = Input.mousePosition;
            if (_mode == PointerMode.None && (_viewingPlanet ? _menu.IsOverReturnButton(mouse) : OverControls(mouse)))
            {
                ClearHover();
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                OnPress(mouse);
                return;
            }

            if (Input.GetMouseButton(0))
            {
                OnHold(mouse);
                return;
            }

            if (Input.GetMouseButtonUp(0))
            {
                if (_mode == PointerMode.Dragging) UpdateDrag(mouse);
                OnRelease();
                return;
            }

            ZoomCamera(Input.mouseScrollDelta.y);
            if (!_viewingPlanet) UpdateMouseHover(mouse);
        }

        private void ZoomCamera(float scroll)
        {
            if (scroll == 0f || Cam == null || Planet == null) return;

            Transform cameraTransform = Cam.transform;
            Vector3 center = Planet.transform.position;
            Vector3 offset = cameraTransform.position - center;
            float distance = offset.magnitude;
            if (distance <= Mathf.Epsilon) return;

            float radius = Planet.transform.TransformVector(Vector3.right * Planet.radius).magnitude;
            float closest = Mathf.Max(radius * 2.2f, radius + Cam.nearClipPlane);
            float farthest = Mathf.Max(closest, radius * 6f);
            float zoomDistance = Mathf.Clamp(distance * Mathf.Pow(0.91f, scroll), closest, farthest);
            cameraTransform.position = center + offset * (zoomDistance / distance);
        }

        private void OnPress(Vector2 mouse)
        {
            _pressPos = mouse;
            _lastMouse = mouse;
            _pressTime = Time.unscaledTime;
            _sphereMoved = false;
            _dragDie = -1;
            _mode = PointerMode.None;

            // 观赏时原来的卡牌、托盘和调试面板区域也可用来拖动星球。
            if (_viewingPlanet)
            {
                _mode = PointerMode.SpherePress;
                return;
            }

            // 调试面板 / 展开图上的点击不参与转球与落子
            if ((_debug != null && _debug.Contains(mouse)) || (_net != null && _net.Contains(mouse))) return;

            if (_tray != null)
            {
                int die = _tray.HitDie(mouse);
                if (die >= 0 && _run.Phase == TurnPhase.Placing)
                {
                    _mode = PointerMode.DiePress;
                    _dragDie = die;
                    return;
                }

                // 托盘面板上的空白/按钮：不转球，也不落子
                if (_tray.Contains(mouse)) return;
            }

            // 球面上按下：拖动就是转球，不动就什么也不做（没有点击选中）
            _mode = PointerMode.SpherePress;
        }

        private void OnHold(Vector2 mouse)
        {
            Vector2 delta = mouse - _lastMouse;
            _lastMouse = mouse;

            bool pastThreshold = (mouse - _pressPos).sqrMagnitude > dragThresholdPx * dragThresholdPx
                                 || Time.unscaledTime - _pressTime > dragHoldSeconds;

            switch (_mode)
            {
                case PointerMode.DiePress:
                    if (!pastThreshold) return;
                    if (_dragDie == _run.PlacedThisTurn)
                    {
                        BeginDrag(mouse);
                    }
                    else
                    {
                        _mode = PointerMode.None;
                        ShowMessage("请先拖动金框内的建筑");
                    }
                    break;

                case PointerMode.Dragging:
                    UpdateDrag(mouse);
                    break;

                case PointerMode.SpherePress:
                    if (!_sphereMoved && pastThreshold) _sphereMoved = true;
                    if (_sphereMoved && delta.sqrMagnitude > 0.0001f && Spin != null)
                    {
                        Spin.RotateBy(delta.x, delta.y, Cam);
                    }
                    break;
            }
        }

        private void OnRelease()
        {
            PointerMode mode = _mode;
            int die = _dragDie;
            int cell = _hoverCell;
            bool valid = _hoverValid;

            ResetPointerState();

            if (mode != PointerMode.Dragging) return;
            ClearHoverHighlight();

            if (valid && cell >= 0)
            {
                PlaceAt(cell);
                if (_ghost != null) _ghost.Hide();
            }
            else
            {
                if (_ghost != null)
                {
                    if (_tray != null) _ghost.FlyBack(_tray.SlotScreenPosition(die));
                    else _ghost.Hide();
                }
                _audio?.PlayGame(TowerAudioCue.BuildingReturn);
                ShowMessage("只能放在当前区域的空格里");
            }
        }

        private void BeginDrag(Vector2 mouse)
        {
            if (_run.Phase != TurnPhase.Placing) return;
            if (_dragDie != _run.PlacedThisTurn) return;

            ClearScoreSequence();
            _mode = PointerMode.Dragging;
            _audio?.PlayGame(TowerAudioCue.BuildingPickup);

            if (_ghost != null)
            {
                int value = _run.Dice[_dragDie];
                _ghost.Show(value, art != null ? art.BuildingIcon(value) : null);
                _ghost.SetPosition(mouse);
            }

            UpdateDrag(mouse);
        }

        private void UpdateDrag(Vector2 mouse)
        {
            if (_ghost != null) _ghost.SetPosition(mouse);

            int cell = PickCell(mouse);
            bool valid = cell >= 0
                         && _dragDie == _run.PlacedThisTurn
                         && _run.State.IsEmpty(cell)
                         && Board.FaceOf(cell) == _run.CurrentFace;

            if (valid)
            {
                _hoverValid = true;
                _hoverCell = cell;
                SetPreview(cell, hoverColor);
                RefreshDragScoring(cell);
            }
            else
            {
                _hoverValid = false;
                _hoverCell = -1;
                _hoverScore = 0;
                ClearHoverHighlight();
            }

            // The 3D district takes the place of the tray image only over
            // legal cells. Keep the image for invalid drops and the whitebox.
            bool projected = valid && art != null && art.PreviewDistrict(cell, _run.Dice[_dragDie]);
            if (_ghost == null) return;
            _ghost.gameObject.SetActive(!projected);
            if (projected) return;
            _ghost.SetValid(valid || cell < 0);
            if (valid && art != null)
            {
                Vector3 normal = art.transform.TransformDirection(PlanetBuildingSurface.CellDirection(cell));
                Vector3 eye = Cam.transform.position - art.transform.position;
                _ghost.ShowAtTarget(mouse, Cam.WorldToScreenPoint(art.transform.position),
                    Vector3.Dot(normal, eye.normalized), art);
            }
        }

        private void RefreshDragScoring(int cell)
        {
            int value = _run.Dice[_dragDie];
            if (_dragScoreCell == cell && _dragScoreValue == value) return;

            _dragScoreCell = cell;
            _dragScoreValue = value;
            ScoringResult result = _run.PreviewPlacement(cell, includeCardActivations: true);
            _hoverScore = result.Total;
            _previewDetail = DescribeContributions(result);
            if (art != null) art.ShowScoreSources(Cam, cell, result.Contributions, _topology);
            else if (Planet != null) Planet.ShowScoreSources(cell, result.Contributions);
            if (_cardBar != null) _cardBar.HighlightTriggeredCards(result.TriggeredCardIds);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelPointer();
        }

        /// <summary>没按鼠标时，鼠标悬停在可放置格上就给高亮 + 预览。</summary>
        private void UpdateMouseHover(Vector2 mouse)
        {
            if (_run.Phase != TurnPhase.Placing || _run.PlacedThisTurn >= _run.Dice.Count)
            {
                ClearHover();
                return;
            }

            int cell = PickCell(mouse);
            bool valid = cell >= 0
                         && _run.State.IsEmpty(cell)
                         && Board.FaceOf(cell) == _run.CurrentFace;

            if (!valid)
            {
                ClearHover();
                return;
            }

            _hoverCell = cell;
            _hoverValid = true;

            if (_previewCell != cell)
            {
                _hoverScore = PreviewScoreFor(cell);
                SetPreview(cell, hoverColor);
            }
        }

        private void ClearHover()
        {
            _hoverValid = false;
            _hoverCell = -1;
            _hoverScore = 0;
            _previewDetail = string.Empty;
            ClearHoverHighlight();
        }

        /// <summary>只高亮一格；换格时先把上一格恢复成区域底色，避免留下色块。</summary>
        private void SetPreview(int cellId, Color color)
        {
            if (_previewCell == cellId) return;
            if (art != null) art.PreviewCell(cellId);

            if (Planet != null)
            {
                if (_previewCell >= 0) Planet.ClearPreview();
                Planet.PreviewCell(cellId, color);
            }

            _previewCell = cellId;
        }

        private void ClearHoverHighlight()
        {
            if (_dragScoreCell >= 0)
            {
                _dragScoreCell = -1;
                if (art != null) art.ClearScoreSources();
                else if (Planet != null) Planet.ClearScoreSources();
                if (_cardBar != null) _cardBar.HighlightTriggeredCards(null);
            }

            if (_previewCell < 0) return;
            _previewCell = -1;
            if (art != null) art.ClearPreview();
            if (Planet != null) Planet.ClearPreview();
        }

        private void CancelPointer(bool playSound = false)
        {
            if (_mode == PointerMode.Dragging && playSound) _audio?.PlayGame(TowerAudioCue.BuildingCancel);
            if (_ghost != null) _ghost.Hide();

            ResetPointerState();
            ClearHoverHighlight();
        }

        private void ResetPointerState()
        {
            _mode = PointerMode.None;
            _dragDie = -1;
            _hoverCell = -1;
            _hoverValid = false;
            _hoverScore = 0;
        }

        // ------------------------------------------------------------------
        // 落子 / 重掷
        // ------------------------------------------------------------------

        private void PlaceAt(int cellId)
        {
            try
            {
                _run.Place(cellId);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
            {
                ShowMessage(ex.Message);
            }
        }

        private void OnRerollClicked()
        {
            if (_run == null || _run.Phase != TurnPhase.Placing) return;
            if (IsInputLocked() || _mode == PointerMode.Dragging) return;

            if (_run.RerollsLeft <= 0)
            {
                ShowMessage("本回合已经重掷过了");
                return;
            }
            if (_run.PlacedThisTurn > 0)
            {
                ShowMessage("已经开始放置，本回合不能再重掷");
                return;
            }

            if (_run.Reroll(0b111))
            {
                _audio?.PlayGame(TowerAudioCue.Reroll);
                RefreshTray();
                ShowMessage("重掷完成");
            }
        }

        private void RefreshTray()
        {
            if (_tray != null && _run != null) _tray.Refresh(_run);
            if (_cardBar != null && _run != null) _cardBar.Refresh(_run);
            RefreshHud();
            RefreshDebugViews();
        }

        private void RefreshDebugViews()
        {
            if (_run == null) return;

            if (_debug != null)
            {
                _debug.Refresh(_run, Spin != null ? Spin.transitionDuration : 0.5f, popupInterval);
            }
            if (_net != null && _net.IsVisible)
            {
                _net.Refresh(_run);
            }
        }

        private void RefreshHud()
        {
            if (_hud == null || _run == null) return;

            bool pending = _pendingKind != PendingKind.None;
            _hud.Refresh(_run, pending, _lastFace);
        }

        /// <summary>底部提示行：拖拽预览 / 悬停预览 / 等待转场 / 空闲。</summary>
        private void UpdateHudText()
        {
            if (_hud == null || _run == null) return;

            // A new preview always takes priority over the previous receipt.
            if (_sequence != null)
            {
                if (!_hoverValid && _mode != PointerMode.Dragging && _sequence.Tick(_hud, _cardBar, _audio))
                {
                    _hud.SetHint(string.Empty);
                    _hud.SetMessage(string.Empty);
                    return;
                }
                ClearScoreSequence();
            }

            if (_run.HasPendingCardChoice)
            {
                _hud.SetHint(string.Empty);
                _hud.SetMessage(string.Empty);
                return;
            }

            string hint;
            string detail = string.IsNullOrEmpty(_previewDetail) ? string.Empty : $"（{_previewDetail}）";
            if (_pendingKind != PendingKind.None || _run.Phase == TurnPhase.RunEnded)
            {
                hint = string.Empty;
            }
            else if (_mode == PointerMode.Dragging)
            {
                hint = _hoverValid ? $"预览  +{_hoverScore}{detail}" : "请移到高亮面内的空格";
            }
            else if (_hoverValid)
            {
                hint = $"预览  +{_hoverScore}{detail}";
            }
            else
            {
                hint = HudView.PlacementHint;
            }

            _hud.SetHint(hint);
            _hud.SetMessage(Time.unscaledTime < _messageUntil ? _message : string.Empty);
        }

        private void ClearScoreSequence()
        {
            if (_sequence == null) return;
            _sequence = null;
            _hud?.HideReceipt();
            if (_dragScoreCell < 0) _cardBar?.HighlightTriggeredCards(null);
        }

        private BigInteger PreviewScoreFor(int cellId)
        {
            if (_run == null || _topology == null) { _previewDetail = string.Empty; return 0; }
            if (_run.PlacedThisTurn >= _run.Dice.Count) { _previewDetail = string.Empty; return 0; }

            ScoringResult result = _run.PreviewPlacement(cellId);
            _previewDetail = DescribeContributions(result);
            return result.Total;
        }

        /// <summary>把这一手的来源拼成「边同数+2、角异数+1、混合街区+3」。</summary>
        private static string DescribeContributions(ScoringResult result)
        {
            if (result == null || result.Contributions.Count == 0) return string.Empty;

            var order = new List<string>(4);
            var sums = new Dictionary<string, BigInteger>(4);

            for (int i = 0; i < result.Contributions.Count; i++)
            {
                ScoreContribution contribution = result.Contributions[i];
                string label = RuleLabel(contribution.RuleId);
                if (!sums.ContainsKey(label))
                {
                    sums[label] = 0;
                    order.Add(label);
                }
                sums[label] += contribution.Amount;
            }

            var builder = new System.Text.StringBuilder();
            for (int i = 0; i < order.Count; i++)
            {
                BigInteger amount = sums[order[i]];
                if (amount <= 0) continue;
                if (builder.Length > 0) builder.Append('、');
                builder.Append(order[i]).Append('+').Append(amount);
            }
            return builder.ToString();
        }

        private static string RuleLabel(string ruleId)
        {
            if (ruleId == Scorer.RuleOrthoSame) return "同类贴边";
            if (ruleId == Scorer.RuleDiagDiff) return "异类斜角";
            if (ruleId != null && ruleId.StartsWith("C.", StringComparison.Ordinal))
                return CardCatalog.Find(ruleId.Substring(2))?.Name ?? "卡牌";
            return "卡牌";
        }

        private int PickCell()
        {
            return PickCell(Input.mousePosition);
        }

        /// <summary>从屏幕坐标拾取格子。显式传坐标，方便用固定点做自测。</summary>
        private int PickCell(Vector2 screenPosition)
        {
            if (Cam == null || _tray?.Contains(screenPosition) == true || OverControls(screenPosition)) return -1;

            Ray ray = Cam.ScreenPointToRay(screenPosition);
            if (art != null) return art.Pick(ray);
            if (!Physics.Raycast(ray, out RaycastHit hit, 100f)) return -1;

            CellView view = hit.collider.GetComponentInParent<CellView>();
            return view != null ? view.CellId : -1;
        }

        private void HandleKeys()
        {
            if (_run == null) return;

            if (Input.GetKeyDown(KeyCode.Escape)) CancelPointer(playSound: true);

            if (Input.GetKeyDown(KeyCode.F1) && _debug != null)
            {
                _debug.Toggle();
                RefreshDebugViews();
            }

            // 文档 3-2：N 是 2D 展开图（原来的 N 重开已挪到调试面板/结算面板）
            if (Input.GetKeyDown(KeyCode.N) && _net != null)
            {
                _net.Toggle();
                if (_net.IsVisible) _net.Refresh(_run);
            }

            if (Input.GetKeyDown(KeyCode.R)) OnRerollClicked();
        }

        // ------------------------------------------------------------------
        // 逻辑事件
        // ------------------------------------------------------------------

        private void OnTurnStarted(TowerRun run)
        {
            CancelPointer();
            ClearHover();

            // 上一手飘字还没播完：画面先停在旧区域，TickPendingTurn 到点再转
            if (_pendingKind == PendingKind.NextTurn || _batchPlacement && art) return;

            BeginTurnVisuals();
        }

        private void BeginTurnVisuals()
        {
            if (_run == null || _run.Phase == TurnPhase.RunEnded) return;

            if (Planet != null) Planet.HighlightRegion(_run.CurrentFace);
            if (art != null) art.HighlightRegion(_run.CurrentFace, _run.State.Faces[(int)_run.CurrentFace]);
            if (Spin != null) Spin.FocusFace(_run.CurrentFace, Cam);
            if (art) art.SetLightingRound(_run.State.RoundIndex, Spin);

            if (_run.State.TurnIndex > 0)
                _audio?.PlayGame(TowerAudioCue.TurnTransition);

            RefreshTray();
        }

        private void OnPlaced(PlacementResult result)
        {
            // 先记下这一回合的画面信息：飘字播完之前，HUD 还停在它上面
            _lastFace = _run.CurrentFace;

            if (Planet != null)
            {
                Planet.SetCellValue(result.CellId, result.Value);
                Planet.HighlightRegion(_run.CurrentFace);
            }

            ClearScoreSequence();
            if (_batchPlacement && art != null)
            {
                art.Place(result, 0f, animate: false);
                return;
            }
            if (art != null && result.Score > 0 && result.Contributions.Count > 0)
                _sequence = new ScoreSequence(result, popupInterval);

            if (art != null) art.Place(result, _sequence?.Resolve ?? 0f);
            else _audio?.PlayGame(TowerAudioCue.BuildingPlace);
            RefreshTray();

            // Keep multiplier inputs and the credited total separate. Whitebox retains final amounts.
            var hits = _sequence?.Sources ?? result.Contributions;
            int count = hits.Count;
            float lead = art != null && count > 0 ? PlacementLanding.ScoreStart : 0f;
            int localHits = 0;
            foreach (var hit in hits)
                if (hit.SourceCellId == result.CellId) localHits++;
            int local = 0;
            for (int i = 0; i < count; i++)
            {
                var contribution = hits[i];
                CellView source = Planet != null ? Planet.GetCell(contribution.SourceCellId) : null;
                if (source == null || source.Face == null) continue;
                bool fromCard = contribution.RuleId != null && contribution.RuleId.StartsWith("C.");
                var origin = art ? PlanetBuildingSurface.CellDirection(contribution.SourceCellId) * (Planet.radius * 1.155f)
                    : source.Face.bounds.center;
                float lane = art && contribution.SourceCellId == result.CellId ? local++ - (localHits - 1) * .5f : 0;
                float volume = 0;
                if (_sequence != null)
                {
                    bool accent = i == count - 1 && _sequence.Level >= ScoreSequence.Tier.Ring;
                    volume = (accent ? 1f : .74f) * Mathf.Min(1f, Mathf.Sqrt(3f / count));
                }
                SpawnFloating(origin, $"+{contribution.Amount}",
                    fromCard ? new Color(.88f, .66f, 1f) : new Color(1f, .93f, .65f),
                    _sequence?.HitAt(i) ?? i * popupInterval, !fromCard, volume, lane);
            }

            // 三颗都放完：等最后一次的 +N 播完，再切下一回合（或出结算）
            if (result.TurnCompleted)
            {
                float lastStart = count > 0 ? (count - 1) * popupInterval : 0f;
                float wait = lead + lastStart + PopupLife + 0.08f;
                if (_sequence != null) wait = Mathf.Max(wait, _sequence.End + .045f);
                // A fast third drop can be worth zero while the previous bonus is still playing.
                foreach (var popup in _floatings)
                    wait = Mathf.Max(wait, popup.Delay + popup.Life - (Time.time - popup.Start) + .08f);
                if (wait < 0.2f) wait = 0.2f;

                bool lastTurn = _run.State.TurnIndex + 1 >= _run.Settings.TurnsPerRun;
                _pendingKind = lastTurn ? PendingKind.Settle : PendingKind.NextTurn;
                _pendingRemaining = wait;
            }
        }

        private void OnRunFinished(TowerRun run)
        {
            CancelPointer();
            ClearHover();

            if (_pendingKind == PendingKind.Settle) return;
            ApplyRunEnd();
        }

        private void FinishResultIntro()
        {
            _result.FinishIntro();
            _framing?.Results(false);
            art?.FinishFinale();
        }

        private void ReviewBest()
        {
            if (!_result.IsVisible || _timeScaleBeforeSettings.HasValue) return;
            FinishResultIntro();
            _result.Review();
            _audio?.PlayUi(TowerAudioCue.ButtonClick);
        }

        private void ViewPlanet()
        {
            if (_run == null || !_run.IsFinished || !_result.IsVisible || _timeScaleBeforeSettings.HasValue) return;
            CancelPointer();
            ClearFloating();
            _hud?.CloseHelp();
            _viewingPlanet = true;
            _debug?.SetVisible(false);
            _net?.SetVisible(false);
            _result.Hide();
            Spin?.StopTransition();
            _framing?.Observe();
            art?.FinishFinale();
            _gameUi.gameObject.SetActive(false);
            _menu.ShowPlanetView(true);
            _audio?.PlayUi(TowerAudioCue.ButtonClick);
        }

        private void ReturnToResult()
        {
            if (!_viewingPlanet) return;
            CancelPointer();
            _viewingPlanet = false;
            _framing?.Results(false);
            _result.Restore();
            _menu.ShowPlanetView(false);
            _audio?.PlayUi(TowerAudioCue.ButtonClick);
        }

        private void ApplyRunEnd()
        {
            if (_run == null) return;

            if (_cardChoice != null) _cardChoice.Hide();
            if (Planet != null) Planet.HighlightRegion(null);
            if (art != null)
            {
                art.HideRegion();
                // Debug fill can skip the intermediate face changes.
                art.SetLightingRound(_run.State.RoundIndex, null);
            }
            RefreshTray();

            _audio?.PlayResult(_run.IsSuccess);
            if (_result == null) return;
            ClearFloating();
            _debug?.SetVisible(false);
            _net?.SetVisible(false);
            _gameUi.gameObject.SetActive(false);
            _framing?.Results(true);
            art?.BeginFinale();
            _result.Show(_run, Planet, Spin, Cam, art);
        }

        private void TickPendingTurn()
        {
            if (_pendingKind == PendingKind.None) return;

            _pendingRemaining -= Time.deltaTime;
            if (_pendingRemaining > 0f) return;

            PendingKind kind = _pendingKind;
            _pendingKind = PendingKind.None;

            if (kind == PendingKind.NextTurn) BeginTurnVisuals();
            else ApplyRunEnd();
        }

        // ------------------------------------------------------------------
        // 调试面板（阶段三 3-1 / 3-3）
        // ------------------------------------------------------------------

        private void OnDebugForceDie(int value)
        {
            if (_run == null || _run.Phase != TurnPhase.Placing || IsInputLocked()) return;

            if (_run.ForceDie(_run.PlacedThisTurn, value))
            {
                RefreshTray();
                ShowMessage($"已强制当前骰子为 {value}");
            }
        }

        private void OnDebugSkipTurn()
        {
            if (_run == null || _run.Phase != TurnPhase.Placing || IsInputLocked()) return;

            if (_run.SkipTurn())
            {
                RefreshTray();
                ShowMessage("已跳过本回合");
            }
        }

        private void OnDebugFillBoard()
        {
            if (_run == null || _run.IsFinished) return;

            AutoPlay(_run.Settings.TurnsPerRun);
            RefreshTray();
            ShowMessage("已自动打满整局");
        }

        private void OnDebugExportCsv()
        {
            if (_run == null) return;

            string path = RunCsvExporter.Export(_run);
            if (string.IsNullOrEmpty(path))
            {
                ShowMessage("CSV 导出失败，见 Console");
                return;
            }

            Debug.Log("[Tower] CSV 已导出：" + path);
            ShowMessage("CSV 已导出：" + System.IO.Path.GetFileName(path), 6f);
        }

        private void OnDebugNewSeed() => RestartNewSeed();

        private void OnDebugRestart() => RestartSameSeed();

        private void OnDebugTransitionDelta(float delta)
        {
            if (Spin == null) return;
            Spin.transitionDuration = Mathf.Clamp(Spin.transitionDuration + delta, 0.1f, 1.5f);
            RefreshTray();
        }

        private void OnDebugPopupDelta(float delta)
        {
            popupInterval = Mathf.Round(Mathf.Clamp(popupInterval + delta, 0.03f, 0.2f) * 100f) / 100f;
            RefreshTray();
        }

        private void OnDebugToggleNet()
        {
            if (_net == null) return;
            _net.Toggle();
            if (_net.IsVisible && _run != null) _net.Refresh(_run);
        }

        // ------------------------------------------------------------------
        // 卡牌
        // ------------------------------------------------------------------

        private void OnCardPicked(int offeredIndex)
        {
            if (_run == null) return;

            if (!_run.ChooseCard(offeredIndex)) return;

            CardChoiceRecord choice = _run.State.CardHistory[_run.CardChoicesMade - 1];
            _cardChoice.Hide();
            RefreshTray();
            _audio?.PlayUi(TowerAudioCue.CardAcquire);
            ShowMessage(choice.WasUpgrade ? $"卡牌已升级 · 等级 {choice.LevelAfterChoice}"
                : $"获得卡牌 · 等级 {choice.LevelAfterChoice}");
        }

        // ------------------------------------------------------------------
        // 飘字
        // ------------------------------------------------------------------

        private void SpawnFloating(Vector3 worldPos, string text, Color color, float delay, bool isOrdinaryScore,
            float volume, float lane)
        {
            if (art && _hud)
            {
                var tag = _hud.GetTag(text, isOrdinaryScore);
                _floatings.Add(new Floating
                {
                    Go = tag.Rect.gameObject, Tag = tag, Origin = worldPos, Start = Time.time,
                    Delay = delay, Life = PopupLife, CueVolume = volume, Lane = lane,
                    IsOrdinaryScore = isOrdinaryScore
                });
                return;
            }
            var go = new GameObject("Fx");
            go.transform.position = worldPos;

            var tmp = go.AddComponent<TextMeshPro>();
            if (Planet != null && Planet.font != null) tmp.font = Planet.font;
            tmp.text = text;
            tmp.color = color;
            tmp.fontSize = 6f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 1f;
            tmp.fontSizeMax = 10f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(0.7f, 0.35f);
            tmp.sortingOrder = 100;
            tmp.raycastTarget = false;
            tmp.enabled = false;

            go.transform.rotation = Cam != null ? Cam.transform.rotation : Quaternion.identity;

            _floatings.Add(new Floating
            {
                Go = go,
                Text = tmp,
                Origin = worldPos,
                Start = Time.time,
                Delay = delay,
                Life = PopupLife,
                BaseColor = color,
                IsOrdinaryScore = isOrdinaryScore,
            });
        }

        private void AnimateFloating()
        {
            bool playScore = false;
            bool playBonus = false;
            for (int i = _floatings.Count - 1; i >= 0; i--)
            {
                Floating f = _floatings[i];
                float age = Time.time - f.Start;

                if (age < f.Delay) continue;

                float t = (age - f.Delay) / f.Life;
                if (t >= 1f || f.Go == null)
                {
                    RecycleFloating(f);
                    _floatings.RemoveAt(i);
                    continue;
                }

                if (f.Tag != null)
                {
                    if (!f.Go.activeSelf)
                    {
                        f.Go.SetActive(true);
                        _audio?.PlayContribution(!f.IsOrdinaryScore, f.CueVolume);
                    }
                    Vector3 screen = Cam.WorldToScreenPoint(art.transform.TransformPoint(f.Origin));
                    f.Tag.Animate(screen, f.Lane, t);
                    continue;
                }
                if (!f.Text.enabled)
                {
                    f.Text.enabled = true;
                    playScore = true;
                    playBonus |= !f.IsOrdinaryScore;
                }

                // 「跳一下」：快速上浮 + 由大缩小 + 后段淡出
                float pop = 1f - t;
                const float scale = 1f;
                Vector3 origin = f.Origin;
                f.Go.transform.position = origin + Vector3.up * (scale * (0.18f * pop * pop + 0.06f * t));
                f.Go.transform.localScale = Vector3.one * (scale * (0.75f + 0.55f * pop));

                Color c = f.BaseColor;
                c.a = t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;
                f.Text.color = c;
            }
            if (playScore) _audio?.PlayScore(playBonus);
        }

        private void RecycleFloating(Floating f)
        {
            if (!f.Go) return;
            if (f.Tag != null) _hud.ReturnTag(f.Tag);
            else Destroy(f.Go);
        }

        private void ClearFloating()
        {
            ClearScoreSequence();
            for (int i = 0; i < _floatings.Count; i++)
            {
                RecycleFloating(_floatings[i]);
            }
            _floatings.Clear();
        }

        private void ShowMessage(string text, float seconds = 2.5f)
        {
            _message = text;
            _messageUntil = Time.unscaledTime + seconds;
        }

        /// <summary>调试/截图用：自动打 N 个回合（每步取当前最高分）。</summary>
        public void AutoPlay(int turns)
        {
            int guard = 0;
            while (_run != null && !_run.IsFinished && _run.State.TurnIndex < turns)
            {
                if (++guard > 600)
                {
                    Debug.LogWarning("AutoPlay 没有收敛，已中止");
                    return;
                }

                if (_run.HasPendingCardChoice)
                {
                    _run.ChooseCard(0);
                    if (_cardChoice != null) _cardChoice.Hide();
                    RefreshTray();
                    continue;
                }

                if (_run.Phase != TurnPhase.Placing) return;

                int value = _run.Dice[_run.PlacedThisTurn];
                int bestCell = -1;
                BigInteger bestScore = int.MinValue;

                foreach (int cell in _run.EmptyCellsOnCurrentFace())
                {
                    ScoringResult probe = _run.EvaluatePlacement(cell, value, _run.PlacedThisTurn);
                    if (probe.Total > bestScore)
                    {
                        bestScore = probe.Total;
                        bestCell = cell;
                    }
                }

                if (bestCell < 0) return;
                // Debug fill runs many placements in one frame. Only the last one needs playback.
                _batchPlacement = _run.State.TurnIndex + 1 < Math.Min(turns, _run.Settings.TurnsPerRun) ||
                    _run.PlacedThisTurn + 1 < _run.Settings.DicePerTurn;
                try { _run.Place(bestCell); }
                finally { _batchPlacement = false; }
            }
        }

    }
}
