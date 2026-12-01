// Structure mapping indicator for ATAS.
// Internal development note: keep this file encoded as UTF-8 so Chinese labels render correctly.

namespace ATAS.Indicators.Technical;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;

using ATAS.Indicators.Drawing;

using OFT.Attributes;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

[DisplayName("结构地图 / Structure Map")]
[Category("Custom")]
[Description("Market structure, order block, FVG, EQH/EQL, and premium-discount zone mapping tool.")]
public class StructureMapAtasIndicator : Indicator
{
	private const int BullishLeg = 1;
	private const int BearishLeg = 0;
	private const int MaxSourceObjectCache = 100;
	private const int MaxRenderedObjectsHardLimit = 500;
	private const int MaxRenderedEqualLevels = 120;
	private const int MaxStyledLineSegments = 128;
	private const int RenderRefreshIntervalMilliseconds = 100;

	private static readonly Color SourceGreen = Color.FromArgb(255, 8, 153, 129);
	private static readonly Color SourceRed = Color.FromArgb(255, 242, 54, 69);
	private static readonly Color SourceBlue = Color.FromArgb(255, 33, 87, 243);
	private static readonly Color SourceGray = Color.FromArgb(255, 135, 139, 148);
	private const string ProfileAppearanceGroup = "08A VOLUME PROFILE / VP 外观";
	private static readonly Color ProfileGuide = Color.FromArgb(74, 147, 166, 186);
	private static readonly Color ProfileLabelBackground = Color.FromArgb(235, 24, 30, 42);
	private static readonly Color MonoBullish = Color.FromArgb(255, 178, 181, 190);
	private static readonly Color MonoBearish = Color.FromArgb(255, 93, 96, 107);

	private readonly PaintbarsDataSeries _paintBars = new("StructureMapPaintBars", "Structure Trend Candles")
	{
		IsHidden = true
	};

	private readonly List<decimal> _opens = new();
	private readonly List<decimal> _highs = new();
	private readonly List<decimal> _lows = new();
	private readonly List<decimal> _closes = new();
	private readonly List<DateTime> _times = new();
	private readonly List<decimal> _parsedHighs = new();
	private readonly List<decimal> _parsedLows = new();
	private readonly List<decimal> _trueRanges = new();
	private readonly List<decimal?> _atrValues = new();
	private readonly List<decimal> _cumulativeTrueRanges = new();

	private readonly SwingPoint _swingHigh = new();
	private readonly SwingPoint _swingLow = new();
	private readonly SwingPoint _internalHigh = new();
	private readonly SwingPoint _internalLow = new();
	private readonly SwingPoint _equalHigh = new();
	private readonly SwingPoint _equalLow = new();
	private readonly StructureDetectorState _swingDetector = new();
	private readonly StructureDetectorState _internalDetector = new();
	private readonly StructureDetectorState _equalDetector = new();
	private readonly TrailingExtremesState _trailing = new();

	private readonly List<StructureEvent> _structureEvents = new();
	private readonly List<SwingLabelEvent> _swingLabels = new();
	private readonly List<OrderBlockZone> _internalOrderBlocks = new();
	private readonly List<OrderBlockZone> _swingOrderBlocks = new();
	private readonly List<FvgZone> _fairValueGaps = new();
	private readonly List<EqualLevel> _equalLevels = new();
	private readonly List<MtfLevel> _mtfLevels = new();
	private readonly List<PremiumDiscountZone> _premiumDiscountZones = new();
	private readonly BoundedKeySet _createdStructureKeys = new(2048);
	private readonly BoundedKeySet _createdOrderBlockKeys = new(1024);
	private readonly BoundedKeySet _createdFvgKeys = new(1024);
	private readonly BoundedKeySet _createdEqualKeys = new(1024);
	private readonly ConcurrentDictionary<FontCacheKey, RenderFont> _fontCache = new();
	private readonly ConcurrentDictionary<PenCacheKey, RenderPen> _penCache = new();
	private RenderSnapshot _renderSnapshot = RenderSnapshot.Empty;
	private readonly SwingVolumeProfile _swingVolumeProfile = new();
	private ProfileSnapshot _profileSnapshot;
	private int _profileStartBar = -1;
	private int _profileLastClosedBar = -1;
	private long _nextRenderRefreshTick;
	private int _lastPublishedBar = -1;

	private readonly RenderStringFormat _centerFormat = new()
	{
		Alignment = StringAlignment.Center,
		LineAlignment = StringAlignment.Center,
		Trimming = StringTrimming.EllipsisCharacter,
		FormatFlags = StringFormatFlags.NoWrap
	};

	private readonly RenderStringFormat _leftFormat = new()
	{
		Alignment = StringAlignment.Near,
		LineAlignment = StringAlignment.Center,
		Trimming = StringTrimming.EllipsisCharacter
	};

	private AggregatedBar _currentFvgBar;
	private bool _hasCurrentFvgBar;
	private DateTime _currentFvgBucket;
	private decimal _fvgDeltaCum;
	private string _lastSignal = "无";
	private string _currentPriceZone = "未确认";
	private int _swingTrendBias;
	private int _internalTrendBias;

	private readonly MtfTracker _dailyTracker = new("D", "PDH", "PDL");
	private readonly MtfTracker _weeklyTracker = new("W", "PWH", "PWL");
	private readonly MtfTracker _monthlyTracker = new("M", "PMH", "PML");

	private ParameterViewLevel _parameterView = ParameterViewLevel.Standard;
	private ColorThemeOption _colorTheme = ColorThemeOption.Default;
	private DisplayMode _mode = DisplayMode.Historical;
	private StyleMode _style = StyleMode.Colored;
	private bool _showTrendCandles;

	private bool _showInternalStructure = true;
	private StructureTagFilter _internalBullishStructure = StructureTagFilter.All;
	private Color _internalBullColor = SourceGreen;
	private StructureTagFilter _internalBearishStructure = StructureTagFilter.All;
	private Color _internalBearColor = SourceRed;
	private bool _internalConfluenceFilter;
	private LabelSizeOption _internalLabelSize = LabelSizeOption.Tiny;

	private bool _showSwingStructure = true;
	private StructureTagFilter _swingBullishStructure = StructureTagFilter.All;
	private Color _swingBullColor = SourceGreen;
	private StructureTagFilter _swingBearishStructure = StructureTagFilter.All;
	private Color _swingBearColor = SourceRed;
	private LabelSizeOption _swingLabelSize = LabelSizeOption.Small;
	private bool _showSwingPoints;
	private int _swingLength = 50;
	private bool _showStrongWeakHighLow = true;

	private StructureConfirmationMode _structureConfirmation = StructureConfirmationMode.Close;
	private int _internalLength = 5;
	private int _atrPeriod = 200;
	private decimal _minBreakAtrMultiplier;
	private bool _showBos = true;
	private bool _showChoch = true;
	private int _maxStructureEvents = 80;

	private bool _showOrderBlocks = true;
	private bool _showInternalOrderBlocks = true;
	private int _internalOrderBlocksSize = 5;
	private bool _showSwingOrderBlocks;
	private int _swingOrderBlocksSize = 5;
	private int _maxOrderBlockCount = 100;
	private OrderBlockFilterMode _orderBlockFilter = OrderBlockFilterMode.Atr;
	private MitigationMethod _orderBlockMitigationMethod = MitigationMethod.Wick;
	private MitigationAction _orderBlockMitigationAction = MitigationAction.Delete;
	private Color _internalBullishOrderBlockColor = Color.FromArgb(255, 49, 121, 245);
	private Color _internalBearishOrderBlockColor = Color.FromArgb(255, 247, 124, 128);
	private Color _swingBullishOrderBlockColor = Color.FromArgb(255, 24, 72, 204);
	private Color _swingBearishOrderBlockColor = Color.FromArgb(255, 178, 40, 51);
	private int _orderBlockOpacity = 20;
	private int _orderBlockBorderWidth = 1;

	private bool _showEqualHighsLows = true;
	private int _equalHighsLowsLength = 3;
	private decimal _equalHighsLowsThreshold = 0.1m;
	private bool _equalUseAtrThreshold = true;
	private int _equalTickThreshold = 4;
	private LabelSizeOption _equalLabelSize = LabelSizeOption.Tiny;

	private bool _showFairValueGaps;
	private bool _fairValueGapsThreshold = true;
	private string _fairValueGapsTimeframe = string.Empty;
	private decimal _fairValueGapMinAtrMultiplier;
	private int _fairValueGapsExtend = 1;
	private int _maxFairValueGapCount = 100;
	private MitigationAction _fairValueGapMitigationAction = MitigationAction.Delete;
	private Color _fairValueGapBullishColor = Color.FromArgb(255, 0, 255, 104);
	private Color _fairValueGapBearishColor = Color.FromArgb(255, 255, 0, 8);
	private int _fairValueGapOpacity = 30;

	private bool _showDailyLevels;
	private VisualLineStyle _dailyLevelsStyle = VisualLineStyle.Solid;
	private Color _dailyLevelsColor = SourceBlue;
	private bool _showWeeklyLevels;
	private VisualLineStyle _weeklyLevelsStyle = VisualLineStyle.Solid;
	private Color _weeklyLevelsColor = SourceBlue;
	private bool _showMonthlyLevels;
	private VisualLineStyle _monthlyLevelsStyle = VisualLineStyle.Solid;
	private Color _monthlyLevelsColor = SourceBlue;

	private bool _showPremiumDiscountZones;
	private bool _showSwingVolumeProfile;
	private int _profileWidthPercent = 16;
	private int _profileRowLimit = 160;
	private int _profileOpacity = 65;
	private int _profileRowGap;
	private Color _profileColor = Color.FromArgb(73, 133, 196);
	private bool _profileUseZoneColors;
	private VolumeProfilePlacement _profilePlacement = VolumeProfilePlacement.AfterLastCandle;
	private bool _profileExtendPocLeft = true;
	private bool _profileShowPocLabel = true;
	private bool _profileHighlightPoc = true;
	private Color _profilePocColor = Color.FromArgb(248, 193, 76);
	private int _profilePocLineWidth = 1;
	private VisualLineStyle _profilePocLineStyle = VisualLineStyle.Solid;
	private bool ShowSwingZones => ShowPremiumDiscountZones || ShowSwingVolumeProfile;
	private Color _premiumZoneColor = SourceRed;
	private Color _equilibriumZoneColor = SourceGray;
	private Color _discountZoneColor = SourceGreen;
	private int _zoneOpacity = 20;

	private bool _showDashboard = true;
	private int _dashboardFontSize = 11;
	private int _dashboardXOffset = 14;
	private int _dashboardYOffset = 14;
	private int _dashboardOpacity = 72;
	private int _dashboardWidth = 315;
	private string _fontFamily = "Microsoft YaHei";
	private int _lineWidth = 1;
	private bool _showRecentObjectsOnly = true;
	private int _recentObjectBars = 500;

	public StructureMapAtasIndicator()
		: base(true)
	{
		DenyToChangePanel = true;
		DrawAbovePrice = true;
		EnableCustomDrawing = true;
		DataSeries[0] = _paintBars;
		// Historical redraws on new bars, chart moves and zoom changes. Intrabar
		// refreshes are requested explicitly at a bounded rate from OnCalculate.
		SubscribeToDrawingEvents(DrawingLayouts.Historical);
	}

	#region 参数区域

	[Display(Name = "参数显示级别 / Parameter View", GroupName = "01 基础显示 / Basic Display", Description = "选择参数面板的阅读复杂度。Simple 聚焦常用开关；Standard 适合日常交易；Expert 用于细节调校。当前面板采用分组排序呈现全部可用参数。", Order = 10)]
	public ParameterViewLevel ParameterView
	{
		get => _parameterView;
		set => SetAndRedraw(ref _parameterView, value);
	}

	[Display(Name = "显示风格 / Display Style", GroupName = "01 基础显示 / Basic Display", Description = "控制整体显示风格。彩色更直观；单色更简洁。建议：需要快速区分方向时用彩色。", Order = 20)]
	public StyleMode Style
	{
		get => _style;
		set => SetAndRecalculate(ref _style, value);
	}

	[Display(Name = "颜色方案 / Color Theme", GroupName = "01 基础显示 / Basic Display", Description = "快速应用常用颜色方案。Default 保持稳健配色；Cyberpunk 提高亮度对比；Monochrome 使用单色风格；Custom 保留手动颜色设置。", Order = 30)]
	public ColorThemeOption ColorTheme
	{
		get => _colorTheme;
		set
		{
			if (_colorTheme == value)
				return;

			_colorTheme = value;
			ApplyColorTheme(value);
			RecalculateValues();
		}
	}

	[Display(Name = "模式 / Mode", GroupName = "08 高级功能 / Advanced Features", Description = "控制历史结构是否保留显示。Historical 显示历史结构；Present 更偏向只显示当前有效结构。建议：默认 Historical。", Order = 110)]
	public DisplayMode Mode
	{
		get => _mode;
		set => SetAndRecalculate(ref _mode, value);
	}

	[Display(Name = "K线染色 / Color Candles", GroupName = "08 高级功能 / Advanced Features", Description = "根据当前内部结构趋势给K线染色。关闭后不影响结构、OB、FVG 识别，只是不改变K线颜色。建议：默认关闭。", Order = 120)]
	public bool ShowTrendCandles
	{
		get => _showTrendCandles;
		set => SetAndRecalculate(ref _showTrendCandles, value);
	}

	[Display(Name = "显示内部结构 / Show Internal Structure", GroupName = "01 基础显示 / Basic Display", Description = "显示更小级别的内部 BOS / CHOCH，适合短线观察细节。建议：短线交易默认开启。", Order = 40)]
	public bool ShowInternalStructure
	{
		get => _showInternalStructure;
		set => SetAndRecalculate(ref _showInternalStructure, value);
	}

	[Display(Name = "内部结构显示类型 / Internal Structure Type", GroupName = "02 结构 / Structure", Description = "统一控制内部结构 BOS / CHOCH 的显示类型。建议：默认显示全部，信号太多时只显示 CHOCH 或 BOS。", Order = 10)]
	public StructureTagFilter InternalStructureType
	{
		get => _internalBullishStructure == _internalBearishStructure ? _internalBullishStructure : StructureTagFilter.All;
		set
		{
			_internalBullishStructure = value;
			_internalBearishStructure = value;
			RecalculateValues();
		}
	}

	[Browsable(false)]
	[Display(Name = "看涨内部结构 / Bullish Structure", GroupName = "02 结构 / Structure", Description = "内部保留参数：看涨方向内部结构标签显示类型。", Order = 11)]
	public StructureTagFilter InternalBullishStructure
	{
		get => _internalBullishStructure;
		set => SetAndRecalculate(ref _internalBullishStructure, value);
	}

	[Display(Name = "内部看涨结构颜色 / Internal Bullish Structure Color", GroupName = "07 高级外观 / Advanced Style", Description = "内部看涨 BOS / CHOCH 的文字和结构线颜色。建议：使用绿色或亮色系。", Order = 10)]
	public Color InternalBullColor
	{
		get => _internalBullColor;
		set => SetAndRedraw(ref _internalBullColor, value);
	}

	[Browsable(false)]
	[Display(Name = "看跌内部结构 / Bearish Structure", GroupName = "02 结构 / Structure", Description = "内部保留参数：看跌方向内部结构标签显示类型。", Order = 12)]
	public StructureTagFilter InternalBearishStructure
	{
		get => _internalBearishStructure;
		set => SetAndRecalculate(ref _internalBearishStructure, value);
	}

	[Display(Name = "内部看跌结构颜色 / Internal Bearish Structure Color", GroupName = "07 高级外观 / Advanced Style", Description = "内部看跌 BOS / CHOCH 的文字和结构线颜色。建议：使用红色或醒目色系。", Order = 20)]
	public Color InternalBearColor
	{
		get => _internalBearColor;
		set => SetAndRedraw(ref _internalBearColor, value);
	}

	[Display(Name = "共振过滤 / Confluence Filter", GroupName = "02 结构 / Structure", Description = "过滤掉部分噪音突破，让内部结构信号更严格。打开后信号更少但更干净。建议：震荡噪音大时开启。", Order = 30)]
	public bool InternalConfluenceFilter
	{
		get => _internalConfluenceFilter;
		set => SetAndRecalculate(ref _internalConfluenceFilter, value);
	}

	[Browsable(false)]
	[Display(Name = "内部标签大小 / Internal Label Size", GroupName = "02 结构 / Structure", Description = "内部保留参数：控制内部 BOS / CHOCH 标签文字大小。", Order = 71)]
	public LabelSizeOption InternalLabelSize
	{
		get => _internalLabelSize;
		set => SetAndRedraw(ref _internalLabelSize, value);
	}

	[Display(Name = "显示摆动结构 / Show Swing Structure", GroupName = "01 基础显示 / Basic Display", Description = "显示更大级别的 Swing BOS / CHOCH，适合判断主结构方向。建议：默认开启。", Order = 50)]
	public bool ShowSwingStructure
	{
		get => _showSwingStructure;
		set => SetAndRecalculate(ref _showSwingStructure, value);
	}

	[Display(Name = "摆动结构显示类型 / Swing Structure Type", GroupName = "02 结构 / Structure", Description = "统一控制摆动结构 BOS / CHOCH 的显示类型。建议：默认显示全部，用于观察主结构变化。", Order = 20)]
	public StructureTagFilter SwingStructureType
	{
		get => _swingBullishStructure == _swingBearishStructure ? _swingBullishStructure : StructureTagFilter.All;
		set
		{
			_swingBullishStructure = value;
			_swingBearishStructure = value;
			RecalculateValues();
		}
	}

	[Browsable(false)]
	[Display(Name = "看涨摆动结构 / Bullish Structure", GroupName = "02 结构 / Structure", Description = "内部保留参数：看涨方向摆动结构标签显示类型。", Order = 21)]
	public StructureTagFilter SwingBullishStructure
	{
		get => _swingBullishStructure;
		set => SetAndRecalculate(ref _swingBullishStructure, value);
	}

	[Display(Name = "看涨结构颜色 / Bullish Structure Color", GroupName = "07 高级外观 / Advanced Style", Description = "摆动看涨 BOS / CHOCH 的文字和结构线颜色。建议：使用绿色或亮色系。", Order = 30)]
	public Color SwingBullColor
	{
		get => _swingBullColor;
		set => SetAndRedraw(ref _swingBullColor, value);
	}

	[Browsable(false)]
	[Display(Name = "看跌摆动结构 / Bearish Structure", GroupName = "02 结构 / Structure", Description = "内部保留参数：看跌方向摆动结构标签显示类型。", Order = 22)]
	public StructureTagFilter SwingBearishStructure
	{
		get => _swingBearishStructure;
		set => SetAndRecalculate(ref _swingBearishStructure, value);
	}

	[Display(Name = "看跌结构颜色 / Bearish Structure Color", GroupName = "07 高级外观 / Advanced Style", Description = "摆动看跌 BOS / CHOCH 的文字和结构线颜色。建议：使用红色或醒目色系。", Order = 40)]
	public Color SwingBearColor
	{
		get => _swingBearColor;
		set => SetAndRedraw(ref _swingBearColor, value);
	}

	[Display(Name = "结构标签大小 / Structure Label Size", GroupName = "02 结构 / Structure", Description = "统一调整内部结构和摆动结构标签大小。建议：图表拥挤时使用极小或小。", Order = 70)]
	public LabelSizeOption StructureLabelSize
	{
		get => _swingLabelSize;
		set
		{
			_internalLabelSize = value;
			_swingLabelSize = value;
			RedrawChart();
		}
	}

	[Browsable(false)]
	[Display(Name = "摆动标签大小 / Swing Label Size", GroupName = "02 结构 / Structure", Description = "内部保留参数：控制摆动 BOS / CHOCH 标签文字大小。", Order = 72)]
	public LabelSizeOption SwingLabelSize
	{
		get => _swingLabelSize;
		set => SetAndRedraw(ref _swingLabelSize, value);
	}

	[Display(Name = "显示摆动点 / Show Swing Points", GroupName = "02 结构 / Structure", Description = "显示 Swing High / Swing Low 关键点标签，如 HH、HL、LH、LL。建议：复盘结构时开启，实盘简洁图表可关闭。", Order = 40)]
	public bool ShowSwingPoints
	{
		get => _showSwingPoints;
		set => SetAndRecalculate(ref _showSwingPoints, value);
	}

	[Parameter]
	[Range(10, 500)]
	[Display(Name = "摆动长度 / Swing Length", GroupName = "02 结构 / Structure", Description = "用于确认 Swing High / Swing Low 的结构长度。数值越大，结构越大级别；数值越小，结构越敏感。建议：默认 50。", Order = 50)]
	public int SwingLength
	{
		get => _swingLength;
		set => SetAndRecalculate(ref _swingLength, Math.Max(10, value));
	}

	[Display(Name = "显示强弱高低点 / Show Strong/Weak High/Low", GroupName = "01 基础显示 / Basic Display", Description = "显示 Strong High、Weak High、Strong Low、Weak Low，用于判断当前结构中哪一侧更容易被扫流动性。建议：默认开启。", Order = 100)]
	public bool ShowStrongWeakHighLow
	{
		get => _showStrongWeakHighLow;
		set => SetAndRedraw(ref _showStrongWeakHighLow, value);
	}

	[Display(Name = "结构确认方式 / Structure Confirmation", GroupName = "08 高级功能 / Advanced Features", Description = "控制结构突破用收盘价还是影线确认。建议：使用收盘价确认更稳健，使用影线确认更敏感。", Order = 130)]
	public StructureConfirmationMode StructureConfirmation
	{
		get => _structureConfirmation;
		set => SetAndRecalculate(ref _structureConfirmation, value);
	}

	[Parameter]
	[Range(1, 100)]
	[Display(Name = "内部结构长度 / Internal Length", GroupName = "08 高级功能 / Advanced Features", Description = "控制内部结构的确认长度。数值越小越敏感，数值越大越稳健。建议：默认 5。", Order = 140)]
	public int InternalLength
	{
		get => _internalLength;
		set => SetAndRecalculate(ref _internalLength, Math.Max(1, value));
	}

	[Parameter]
	[Range(1, 1000)]
	[Display(Name = "ATR长度 / ATR Length", GroupName = "08 高级功能 / Advanced Features", Description = "用于 OB 波动过滤、EQH/EQL ATR 阈值和扩展过滤的 ATR 周期。建议：默认 200，降低会更敏感。", Order = 150)]
	public int ATRPeriod
	{
		get => _atrPeriod;
		set => SetAndRecalculate(ref _atrPeriod, Math.Max(1, value));
	}

	[Parameter]
	[Range(typeof(decimal), "0", "20")]
	[Display(Name = "最小突破距离 / Min Break ATR Multiplier", GroupName = "08 高级功能 / Advanced Features", Description = "要求 BOS / CHOCH 至少突破指定 ATR 倍数。建议：默认 0；提高后信号更少、更严格。", Order = 160)]
	public decimal MinBreakAtrMultiplier
	{
		get => _minBreakAtrMultiplier;
		set => SetAndRecalculate(ref _minBreakAtrMultiplier, Math.Max(0m, value));
	}

	[Display(Name = "显示BOS / Show BOS", GroupName = "08 高级功能 / Advanced Features", Description = "控制 BOS 标签和结构线是否显示，不影响内部识别状态。建议：默认开启。", Order = 170)]
	public bool ShowBOS
	{
		get => _showBos;
		set => SetAndRedraw(ref _showBos, value);
	}

	[Display(Name = "显示CHOCH / Show CHOCH", GroupName = "08 高级功能 / Advanced Features", Description = "控制 CHOCH 标签和结构线是否显示，不影响内部识别状态。建议：默认开启。", Order = 180)]
	public bool ShowCHOCH
	{
		get => _showChoch;
		set => SetAndRedraw(ref _showChoch, value);
	}

	[Parameter]
	[Range(10, 500)]
	[Display(Name = "最大结构事件 / Max Structure Events", GroupName = "08 高级功能 / Advanced Features", Description = "限制最多绘制的结构事件数量，避免图表对象过多。建议：保持默认，性能较弱时降低。", Order = 190)]
	public int MaxStructureEvents
	{
		get => _maxStructureEvents;
		set => SetAndRedraw(ref _maxStructureEvents, Clamp(value, 10, MaxRenderedObjectsHardLimit));
	}

	[Display(Name = "显示订单块 / Show Order Blocks", GroupName = "01 基础显示 / Basic Display", Description = "统一控制内部 OB 和摆动 OB 是否显示。关闭后不影响结构识别，只隐藏订单块区域。建议：默认开启。", Order = 60)]
	public bool ShowOrderBlocks
	{
		get => _showOrderBlocks;
		set => SetAndRedraw(ref _showOrderBlocks, value);
	}

	[Display(Name = "显示内部订单块 / Show Internal Order Blocks", GroupName = "03 订单块 / Order Blocks", Description = "显示内部结构产生的 OB，适合短线观察。建议：默认开启。", Order = 10)]
	public bool ShowInternalOrderBlocks
	{
		get => _showInternalOrderBlocks;
		set => SetAndRecalculate(ref _showInternalOrderBlocks, value);
	}

	[Parameter]
	[Range(1, 20)]
	[Display(Name = "内部OB数量 / Internal OB Count", GroupName = "03 订单块 / Order Blocks", Description = "控制内部结构产生的 OB 显示数量。建议：默认 5，图表拥挤时降低。", Order = 30)]
	public int InternalOrderBlocksSize
	{
		get => _internalOrderBlocksSize;
		set => SetAndRedraw(ref _internalOrderBlocksSize, Clamp(value, 1, 20));
	}

	[Display(Name = "显示摆动订单块 / Show Swing Order Blocks", GroupName = "03 订单块 / Order Blocks", Description = "显示摆动结构产生的 OB，更适合大级别关键区。建议：需要大级别区域时开启。", Order = 20)]
	public bool ShowSwingOrderBlocks
	{
		get => _showSwingOrderBlocks;
		set => SetAndRecalculate(ref _showSwingOrderBlocks, value);
	}

	[Parameter]
	[Range(1, 20)]
	[Display(Name = "摆动OB数量 / Swing OB Count", GroupName = "03 订单块 / Order Blocks", Description = "控制摆动结构产生的 OB 显示数量。建议：默认 5，图表拥挤时降低。", Order = 40)]
	public int SwingOrderBlocksSize
	{
		get => _swingOrderBlocksSize;
		set => SetAndRedraw(ref _swingOrderBlocksSize, Clamp(value, 1, 20));
	}

	[Parameter]
	[Range(1, 200)]
	[Display(Name = "最大OB缓存数量 / Max OB Count", GroupName = "08 高级功能 / Advanced Features", Description = "限制 OB 缓存数量，避免历史对象过多影响性能。建议：保持默认，性能较弱时降低。", Order = 200)]
	public int MaxOrderBlockCount
	{
		get => _maxOrderBlockCount;
		set => SetAndRecalculate(ref _maxOrderBlockCount, Clamp(value, 1, 200));
	}

	[Display(Name = "OB过滤方式 / OB Filter", GroupName = "03 订单块 / Order Blocks", Description = "过滤异常波动K线，避免把极端长K错误识别为有效 OB。建议：默认 ATR。", Order = 50)]
	public OrderBlockFilterMode OrderBlockFilter
	{
		get => _orderBlockFilter;
		set => SetAndRecalculate(ref _orderBlockFilter, value);
	}

	[Display(Name = "OB失效方式 / OB Mitigation", GroupName = "03 订单块 / Order Blocks", Description = "控制 OB 失效判定方式。High/Low 更敏感，Close 更严格。建议：短线用 High/Low，保守确认用 Close。", Order = 60)]
	public MitigationMethod OrderBlockMitigationMethod
	{
		get => _orderBlockMitigationMethod;
		set => SetAndRecalculate(ref _orderBlockMitigationMethod, value);
	}

	[Display(Name = "OB失效后处理 / OB Mitigation Action", GroupName = "08 高级功能 / Advanced Features", Description = "控制 OB 失效后删除、停止延伸或变灰。建议：默认 Delete，想保留历史区域时可选择 StopExtend 或 Gray。", Order = 210)]
	public MitigationAction OrderBlockMitigationAction
	{
		get => _orderBlockMitigationAction;
		set => SetAndRecalculate(ref _orderBlockMitigationAction, value);
	}

	[Display(Name = "内部看涨OB颜色 / Internal Bullish OB Color", GroupName = "07 高级外观 / Advanced Style", Description = "内部看涨订单块颜色。建议：使用较浅的支撑区域颜色。", Order = 50)]
	public Color InternalBullishOrderBlockColor
	{
		get => _internalBullishOrderBlockColor;
		set => SetAndRedraw(ref _internalBullishOrderBlockColor, value);
	}

	[Display(Name = "内部看跌OB颜色 / Internal Bearish OB Color", GroupName = "07 高级外观 / Advanced Style", Description = "内部看跌订单块颜色。建议：使用较浅的压力区域颜色。", Order = 60)]
	public Color InternalBearishOrderBlockColor
	{
		get => _internalBearishOrderBlockColor;
		set => SetAndRedraw(ref _internalBearishOrderBlockColor, value);
	}

	[Display(Name = "摆动看涨OB颜色 / Swing Bullish OB Color", GroupName = "07 高级外观 / Advanced Style", Description = "摆动级别看涨订单块颜色。建议：使用更深或更明显的支撑区域颜色。", Order = 70)]
	public Color BullishOrderBlockColor
	{
		get => _swingBullishOrderBlockColor;
		set => SetAndRedraw(ref _swingBullishOrderBlockColor, value);
	}

	[Display(Name = "摆动看跌OB颜色 / Swing Bearish OB Color", GroupName = "07 高级外观 / Advanced Style", Description = "摆动级别看跌订单块颜色。建议：使用更深或更明显的压力区域颜色。", Order = 80)]
	public Color BearishOrderBlockColor
	{
		get => _swingBearishOrderBlockColor;
		set => SetAndRedraw(ref _swingBearishOrderBlockColor, value);
	}

	[Parameter]
	[Range(0, 100)]
	[Display(Name = "OB透明度 / OB Opacity", GroupName = "07 高级外观 / Advanced Style", Description = "控制 OB 区域填充透明度。建议：保持默认，避免遮挡K线。", Order = 130)]
	public int OrderBlockOpacity
	{
		get => _orderBlockOpacity;
		set => SetAndRedraw(ref _orderBlockOpacity, Clamp(value, 0, 100));
	}

	[Parameter]
	[Range(0, 8)]
	[Display(Name = "边框宽度 / Border Width", GroupName = "07 高级外观 / Advanced Style", Description = "控制摆动 OB 边框宽度；内部 OB 默认更轻。建议：保持默认。", Order = 160)]
	public int OrderBlockBorderWidth
	{
		get => _orderBlockBorderWidth;
		set => SetAndRedraw(ref _orderBlockBorderWidth, Clamp(value, 0, 8));
	}

	[Display(Name = "显示FVG / Show FVG", GroupName = "01 基础显示 / Basic Display", Description = "显示价格快速移动留下的 FVG 区域，用于观察潜在回补和支撑阻力。建议：新手可先关闭，熟悉后再开启。", Order = 70)]
	public bool ShowFairValueGaps
	{
		get => _showFairValueGaps;
		set => SetAndRecalculate(ref _showFairValueGaps, value);
	}

	[Display(Name = "自动阈值 / Auto Threshold", GroupName = "04 FVG / Fair Value Gap", Description = "自动过滤过小 FVG，减少噪音。建议：默认开启。", Order = 10)]
	public bool FairValueGapsThreshold
	{
		get => _fairValueGapsThreshold;
		set => SetAndRecalculate(ref _fairValueGapsThreshold, value);
	}

	[Display(Name = "FVG时间周期 / FVG Timeframe", GroupName = "04 FVG / Fair Value Gap", Description = "选择 FVG 的计算周期。留空表示当前图表周期；填写 5、15、1H、D 等会使用当前图表K线聚合近似。建议：默认留空。", Order = 20)]
	public string FairValueGapsTimeframe
	{
		get => _fairValueGapsTimeframe;
		set => SetAndRecalculate(ref _fairValueGapsTimeframe, value ?? string.Empty);
	}

	[Parameter]
	[Range(typeof(decimal), "0", "20")]
	[Display(Name = "FVG最小大小 / FVG Min ATR Multiplier", GroupName = "08 高级功能 / Advanced Features", Description = "要求 FVG 至少达到指定 ATR 倍数。建议：默认 0；提高后只保留更大的缺口。", Order = 220)]
	public decimal FairValueGapMinAtrMultiplier
	{
		get => _fairValueGapMinAtrMultiplier;
		set => SetAndRecalculate(ref _fairValueGapMinAtrMultiplier, Math.Max(0m, value));
	}

	[Parameter]
	[Range(0, 100)]
	[Display(Name = "FVG延伸 / Extend FVG", GroupName = "04 FVG / Fair Value Gap", Description = "控制 FVG 向右延伸的K线数量。数值越大，FVG 区域显示越长。建议：默认 1。", Order = 30)]
	public int FairValueGapsExtend
	{
		get => _fairValueGapsExtend;
		set => SetAndRecalculate(ref _fairValueGapsExtend, Math.Max(0, value));
	}

	[Parameter]
	[Range(1, 200)]
	[Display(Name = "最大FVG数量 / Max FVG Count", GroupName = "08 高级功能 / Advanced Features", Description = "限制 FVG 缓存和绘制数量，避免对象过多影响性能。建议：保持默认，性能较弱时降低。", Order = 230)]
	public int MaxFairValueGapCount
	{
		get => _maxFairValueGapCount;
		set => SetAndRecalculate(ref _maxFairValueGapCount, Clamp(value, 1, 200));
	}

	[Display(Name = "FVG回补后处理 / FVG Mitigation Action", GroupName = "08 高级功能 / Advanced Features", Description = "控制 FVG 被回补后删除、停止延伸或变灰。建议：默认 Delete，想保留历史区域时可选择 StopExtend 或 Gray。", Order = 240)]
	public MitigationAction FairValueGapMitigationAction
	{
		get => _fairValueGapMitigationAction;
		set => SetAndRecalculate(ref _fairValueGapMitigationAction, value);
	}

	[Display(Name = "看涨FVG颜色 / Bullish FVG Color", GroupName = "07 高级外观 / Advanced Style", Description = "看涨 FVG 区域颜色。建议：使用绿色或蓝绿色。", Order = 90)]
	public Color FairValueGapBullishColor
	{
		get => _fairValueGapBullishColor;
		set => SetAndRedraw(ref _fairValueGapBullishColor, value);
	}

	[Display(Name = "看跌FVG颜色 / Bearish FVG Color", GroupName = "07 高级外观 / Advanced Style", Description = "看跌 FVG 区域颜色。建议：使用红色或橙红色。", Order = 100)]
	public Color FairValueGapBearishColor
	{
		get => _fairValueGapBearishColor;
		set => SetAndRedraw(ref _fairValueGapBearishColor, value);
	}

	[Parameter]
	[Range(0, 100)]
	[Display(Name = "FVG透明度 / FVG Opacity", GroupName = "07 高级外观 / Advanced Style", Description = "控制 FVG 区域填充透明度。建议：保持默认，避免遮挡K线。", Order = 140)]
	public int FairValueGapOpacity
	{
		get => _fairValueGapOpacity;
		set => SetAndRedraw(ref _fairValueGapOpacity, Clamp(value, 0, 100));
	}

	[Display(Name = "显示EQH/EQL / Show EQH/EQL", GroupName = "01 基础显示 / Basic Display", Description = "显示等高 EQH 和等低 EQL，用于识别流动性聚集区。建议：默认开启。", Order = 80)]
	public bool ShowEqualHighsLows
	{
		get => _showEqualHighsLows;
		set => SetAndRecalculate(ref _showEqualHighsLows, value);
	}

	[Parameter]
	[Range(1, 100)]
	[Display(Name = "确认K线数量 / Bars Confirmation", GroupName = "05 EQH/EQL / Equal High Low", Description = "用于确认 EQH/EQL 的K线数量。数值越大，信号越严格。建议：默认 3。", Order = 10)]
	public int EqualHighsLowsLength
	{
		get => _equalHighsLowsLength;
		set => SetAndRecalculate(ref _equalHighsLowsLength, Math.Max(1, value));
	}

	[Parameter]
	[Range(typeof(decimal), "0", "0.5")]
	[Display(Name = "阈值 / Threshold", GroupName = "05 EQH/EQL / Equal High Low", Description = "判断两个高点/低点是否足够接近。数值越小越严格，数值越大越宽松。建议：默认 0.1。", Order = 20)]
	public decimal EqualHighsLowsThreshold
	{
		get => _equalHighsLowsThreshold;
		set => SetAndRecalculate(ref _equalHighsLowsThreshold, Clamp(value, 0m, 0.5m));
	}

	[Display(Name = "使用ATR阈值 / Use ATR Threshold", GroupName = "08 高级功能 / Advanced Features", Description = "开启后使用 ATR * Threshold 判断 EQH/EQL；关闭后使用 Tick 阈值。建议：默认开启。", Order = 250)]
	public bool EqualUseAtrThreshold
	{
		get => _equalUseAtrThreshold;
		set => SetAndRecalculate(ref _equalUseAtrThreshold, value);
	}

	[Parameter]
	[Range(1, 200)]
	[Display(Name = "Tick阈值 / EQ Tick Threshold", GroupName = "08 高级功能 / Advanced Features", Description = "关闭 ATR 阈值后使用的 tick 距离容差。建议：仅在不用 ATR 阈值时调整。", Order = 260)]
	public int EqualTickThreshold
	{
		get => _equalTickThreshold;
		set => SetAndRecalculate(ref _equalTickThreshold, Math.Max(1, value));
	}

	[Display(Name = "EQH/EQL标签大小 / EQH/EQL Label Size", GroupName = "05 EQH/EQL / Equal High Low", Description = "控制 EQH/EQL 标签文字大小。建议：默认 Tiny。", Order = 30)]
	public LabelSizeOption EqualLabelSize
	{
		get => _equalLabelSize;
		set => SetAndRedraw(ref _equalLabelSize, value);
	}

	[Display(Name = "每日高低点 / Daily High Low", GroupName = "08 高级功能 / Advanced Features", Description = "显示日线级别高低点。建议：默认关闭，需要观察前日高低点时开启。", Order = 300)]
	public bool ShowDailyLevels
	{
		get => _showDailyLevels;
		set => SetAndRedraw(ref _showDailyLevels, value);
	}

	[Display(Name = "每日高低点线型 / Daily Style", GroupName = "08 高级功能 / Advanced Features", Description = "控制每日高低点线型。建议：默认 Solid。", Order = 310)]
	public VisualLineStyle DailyLevelsStyle
	{
		get => _dailyLevelsStyle;
		set => SetAndRedraw(ref _dailyLevelsStyle, value);
	}

	[Display(Name = "每日高低点颜色 / Daily Color", GroupName = "07 高级外观 / Advanced Style", Description = "每日高低点线条和标签颜色。建议：默认蓝色。", Order = 170)]
	public Color DailyLevelsColor
	{
		get => _dailyLevelsColor;
		set => SetAndRedraw(ref _dailyLevelsColor, value);
	}

	[Display(Name = "每周高低点 / Weekly High Low", GroupName = "08 高级功能 / Advanced Features", Description = "显示周线级别高低点。建议：默认关闭，需要观察前周高低点时开启。", Order = 320)]
	public bool ShowWeeklyLevels
	{
		get => _showWeeklyLevels;
		set => SetAndRedraw(ref _showWeeklyLevels, value);
	}

	[Display(Name = "每周高低点线型 / Weekly Style", GroupName = "08 高级功能 / Advanced Features", Description = "控制每周高低点线型。建议：默认 Solid。", Order = 330)]
	public VisualLineStyle WeeklyLevelsStyle
	{
		get => _weeklyLevelsStyle;
		set => SetAndRedraw(ref _weeklyLevelsStyle, value);
	}

	[Display(Name = "每周高低点颜色 / Weekly Color", GroupName = "07 高级外观 / Advanced Style", Description = "每周高低点线条和标签颜色。建议：默认蓝色。", Order = 180)]
	public Color WeeklyLevelsColor
	{
		get => _weeklyLevelsColor;
		set => SetAndRedraw(ref _weeklyLevelsColor, value);
	}

	[Display(Name = "每月高低点 / Monthly High Low", GroupName = "08 高级功能 / Advanced Features", Description = "显示月线级别高低点。建议：默认关闭，需要观察前月高低点时开启。", Order = 340)]
	public bool ShowMonthlyLevels
	{
		get => _showMonthlyLevels;
		set => SetAndRedraw(ref _showMonthlyLevels, value);
	}

	[Display(Name = "每月高低点线型 / Monthly Style", GroupName = "08 高级功能 / Advanced Features", Description = "控制每月高低点线型。建议：默认 Solid。", Order = 350)]
	public VisualLineStyle MonthlyLevelsStyle
	{
		get => _monthlyLevelsStyle;
		set => SetAndRedraw(ref _monthlyLevelsStyle, value);
	}

	[Display(Name = "每月高低点颜色 / Monthly Color", GroupName = "07 高级外观 / Advanced Style", Description = "每月高低点线条和标签颜色。建议：默认蓝色。", Order = 190)]
	public Color MonthlyLevelsColor
	{
		get => _monthlyLevelsColor;
		set => SetAndRedraw(ref _monthlyLevelsColor, value);
	}

	[Display(Name = "显示高估折价区 / Premium/Discount Zones", GroupName = "08 PREMIUM & DISCOUNT ZONES / 高估折价区", Description = "显示当前 Swing 区间内的 Premium、Equilibrium、Discount 区域，用于判断价格处于高位、均衡位还是折价位。TV原名：Premium/Discount Zones。建议：默认关闭。", Order = 10)]
	public bool ShowPremiumDiscountZones
	{
		get => _showPremiumDiscountZones;
		set => SetAndRecalculate(ref _showPremiumDiscountZones, value);
	}

	[Display(Name = "显示 Swing 成交量分布 / VP", GroupName = "08 PREMIUM & DISCOUNT ZONES / 高估折价区", Description = "在高估折价区右侧绘制已收盘K线的逐价成交量，并标出 POC。开启时同时显示高估折价区。", Order = 15)]
	public bool ShowSwingVolumeProfile
	{
		get => _showSwingVolumeProfile;
		set => SetAndRecalculate(ref _showSwingVolumeProfile, value);
	}

	[Display(Name = "VP 位置", GroupName = ProfileAppearanceGroup, Order = 10)]
	public VolumeProfilePlacement ProfilePlacement
	{
		get => _profilePlacement;
		set => SetAndRedraw(ref _profilePlacement, value);
	}

	[Range(5, 35)]
	[Display(Name = "柱宽（图表宽度 %）", GroupName = ProfileAppearanceGroup, Order = 20)]
	public int ProfileWidthPercent
	{
		get => _profileWidthPercent;
		set => SetAndRedraw(ref _profileWidthPercent, Clamp(value, 5, 35));
	}

	[Range(SwingVolumeProfile.MinimumRows, SwingVolumeProfile.MaximumRows)]
	[Display(Name = "最多价位行数", GroupName = ProfileAppearanceGroup, Description = "按实际 Tick 划分价位。区间较宽时自动合并相邻价位。", Order = 30)]
	public int ProfileRowLimit
	{
		get => _profileRowLimit;
		set => SetAndRecalculate(ref _profileRowLimit, Clamp(value, SwingVolumeProfile.MinimumRows, SwingVolumeProfile.MaximumRows));
	}

	[Range(0, 3)]
	[Display(Name = "柱间距（像素）", GroupName = ProfileAppearanceGroup, Order = 40)]
	public int ProfileRowGap
	{
		get => _profileRowGap;
		set => SetAndRedraw(ref _profileRowGap, Clamp(value, 0, 3));
	}

	[Display(Name = "柱条颜色", GroupName = ProfileAppearanceGroup, Order = 50)]
	public Color ProfileColor
	{
		get => _profileColor;
		set => SetAndRedraw(ref _profileColor, value);
	}

	[Range(0, 100)]
	[Display(Name = "柱条不透明度（%）", GroupName = ProfileAppearanceGroup, Order = 60)]
	public int ProfileOpacity
	{
		get => _profileOpacity;
		set => SetAndRedraw(ref _profileOpacity, Clamp(value, 0, 100));
	}

	[Display(Name = "沿用高估折价区配色", GroupName = ProfileAppearanceGroup, Order = 70)]
	public bool ProfileUseZoneColors
	{
		get => _profileUseZoneColors;
		set => SetAndRedraw(ref _profileUseZoneColors, value);
	}

	[Display(Name = "高亮 POC 所在行", GroupName = ProfileAppearanceGroup, Order = 80)]
	public bool ProfileHighlightPoc
	{
		get => _profileHighlightPoc;
		set => SetAndRedraw(ref _profileHighlightPoc, value);
	}

	[Display(Name = "POC 向左延伸至 Swing 起点", GroupName = ProfileAppearanceGroup, Order = 90)]
	public bool ProfileExtendPocLeft
	{
		get => _profileExtendPocLeft;
		set => SetAndRedraw(ref _profileExtendPocLeft, value);
	}

	[Display(Name = "显示 POC 价格标签", GroupName = ProfileAppearanceGroup, Order = 100)]
	public bool ProfileShowPocLabel
	{
		get => _profileShowPocLabel;
		set => SetAndRedraw(ref _profileShowPocLabel, value);
	}

	[Display(Name = "POC 颜色", GroupName = ProfileAppearanceGroup, Order = 110)]
	public Color ProfilePocColor
	{
		get => _profilePocColor;
		set => SetAndRedraw(ref _profilePocColor, value);
	}

	[Range(1, 5)]
	[Display(Name = "POC 线宽", GroupName = ProfileAppearanceGroup, Order = 120)]
	public int ProfilePocLineWidth
	{
		get => _profilePocLineWidth;
		set => SetAndRedraw(ref _profilePocLineWidth, Clamp(value, 1, 5));
	}

	[Display(Name = "POC 线型", GroupName = ProfileAppearanceGroup, Order = 130)]
	public VisualLineStyle ProfilePocLineStyle
	{
		get => _profilePocLineStyle;
		set => SetAndRedraw(ref _profilePocLineStyle, value);
	}

	[Display(Name = "高估区颜色 / Premium Zone", GroupName = "08 PREMIUM & DISCOUNT ZONES / 高估折价区", Description = "当前结构区间上方高估区域颜色，通常不适合追多。TV原名：Premium Zone。建议：默认红色。", Order = 20)]
	public Color PremiumZoneColor
	{
		get => _premiumZoneColor;
		set => SetAndRedraw(ref _premiumZoneColor, value);
	}

	[Display(Name = "均衡区颜色 / Equilibrium Zone", GroupName = "08 PREMIUM & DISCOUNT ZONES / 高估折价区", Description = "当前结构区间中间平衡区域，通常是多空争夺位置。TV原名：Equilibrium Zone。建议：默认灰色。", Order = 30)]
	public Color EquilibriumZoneColor
	{
		get => _equilibriumZoneColor;
		set => SetAndRedraw(ref _equilibriumZoneColor, value);
	}

	[Display(Name = "折价区颜色 / Discount Zone", GroupName = "08 PREMIUM & DISCOUNT ZONES / 高估折价区", Description = "当前结构区间下方折价区域颜色，通常更适合寻找多头回踩机会。TV原名：Discount Zone。建议：默认绿色。", Order = 40)]
	public Color DiscountZoneColor
	{
		get => _discountZoneColor;
		set => SetAndRedraw(ref _discountZoneColor, value);
	}

	[Parameter]
	[Range(0, 100)]
	[Display(Name = "区域透明度 / Zone Opacity", GroupName = "08 PREMIUM & DISCOUNT ZONES / 高估折价区", Description = "ATAS扩展参数，控制 Premium/Equilibrium/Discount 区域透明度。TV原版区域颜色内置透明度。建议：保持默认，避免遮挡K线。", Order = 50)]
	public int ZoneOpacity
	{
		get => _zoneOpacity;
		set => SetAndRedraw(ref _zoneOpacity, Clamp(value, 0, 100));
	}

	[Display(Name = "显示状态面板 / Show Dashboard", GroupName = "09 DASHBOARD / 状态面板", Description = "ATAS扩展参数，显示当前结构、最近信号、所在区域、追单建议、OB/FVG 数量。TV原版没有 Dashboard。建议：需要快速阅读状态时开启。", Order = 10)]
	public bool ShowDashboard
	{
		get => _showDashboard;
		set => SetAndRedraw(ref _showDashboard, value);
	}

	[Parameter]
	[Range(8, 28)]
	[Display(Name = "面板字体大小 / Dashboard Font Size", GroupName = "09 DASHBOARD / 状态面板", Description = "控制状态面板文字大小。TV原版没有该参数。建议：根据屏幕分辨率调整。", Order = 20)]
	public int DashboardFontSize
	{
		get => _dashboardFontSize;
		set => SetAndRedraw(ref _dashboardFontSize, Clamp(value, 8, 28));
	}

	[Parameter]
	[Range(0, 800)]
	[Display(Name = "面板X偏移 / Dashboard X Offset", GroupName = "09 DASHBOARD / 状态面板", Description = "控制状态面板距离图表右侧的像素距离。TV原版没有该参数。建议：避免遮挡价格轴或K线。", Order = 30)]
	public int DashboardXOffset
	{
		get => _dashboardXOffset;
		set => SetAndRedraw(ref _dashboardXOffset, Math.Max(0, value));
	}

	[Parameter]
	[Range(0, 800)]
	[Display(Name = "面板Y偏移 / Dashboard Y Offset", GroupName = "09 DASHBOARD / 状态面板", Description = "控制状态面板距离图表顶部的像素距离。TV原版没有该参数。建议：避免遮挡主交易区域。", Order = 40)]
	public int DashboardYOffset
	{
		get => _dashboardYOffset;
		set => SetAndRedraw(ref _dashboardYOffset, Math.Max(0, value));
	}

	[Parameter]
	[Range(0, 100)]
	[Display(Name = "面板透明度 / Dashboard Opacity", GroupName = "09 DASHBOARD / 状态面板", Description = "控制状态面板背景透明度。TV原版没有该参数。建议：文字清晰且不遮挡K线即可。", Order = 50)]
	public int DashboardOpacity
	{
		get => _dashboardOpacity;
		set => SetAndRedraw(ref _dashboardOpacity, Clamp(value, 0, 100));
	}

	[Parameter]
	[Range(180, 800)]
	[Display(Name = "面板宽度 / Dashboard Width", GroupName = "09 DASHBOARD / 状态面板", Description = "控制状态面板宽度。TV原版没有该参数。建议：中文显示不换行时适当加宽。", Order = 60)]
	public int DashboardWidth
	{
		get => _dashboardWidth;
		set => SetAndRedraw(ref _dashboardWidth, Clamp(value, 180, 800));
	}

	[Display(Name = "字体 / Font Family", GroupName = "10 VISUALIZATION / 高级显示", Description = "ATAS扩展参数，控制中文标签和面板字体。TV原版没有该参数。建议：Windows 使用 Microsoft YaHei。", Order = 10)]
	public string FontFamily
	{
		get => _fontFamily;
		set => SetAndRedraw(ref _fontFamily, string.IsNullOrWhiteSpace(value) ? "Microsoft YaHei" : value);
	}

	[Parameter]
	[Range(1, 8)]
	[Display(Name = "线宽 / Line Width", GroupName = "10 VISUALIZATION / 高级显示", Description = "ATAS扩展参数，控制结构线、EQH/EQL 线和高低点线宽。TV原版通过线对象样式控制。建议：保持默认。", Order = 20)]
	public int LineWidth
	{
		get => _lineWidth;
		set => SetAndRedraw(ref _lineWidth, Clamp(value, 1, 8));
	}

	[Display(Name = "仅显示近期对象 / Show Recent Objects Only", GroupName = "10 VISUALIZATION / 高级显示", Description = "ATAS扩展参数，只绘制近期对象以减少图表压力。TV原版受对象数量限制。建议：默认开启。", Order = 30)]
	public bool ShowRecentObjectsOnly
	{
		get => _showRecentObjectsOnly;
		set => SetAndRedraw(ref _showRecentObjectsOnly, value);
	}

	[Parameter]
	[Range(50, 5000)]
	[Display(Name = "近期对象Bar数 / Recent Object Bars", GroupName = "10 VISUALIZATION / 高级显示", Description = "ATAS扩展参数，控制仅显示近期对象时回看的 Bar 数。TV原版没有该参数。建议：根据电脑性能调整。", Order = 40)]
	public int RecentObjectBars
	{
		get => _recentObjectBars;
		set => SetAndRedraw(ref _recentObjectBars, Clamp(value, 50, 5000));
	}

	#endregion

	#region 数据结构区域

	private sealed class SwingPoint
	{
		public decimal CurrentLevel { get; set; }
		public decimal LastLevel { get; set; }
		public bool HasCurrent { get; set; }
		public bool HasLast { get; set; }
		public bool Crossed { get; set; }
		public DateTime BarTime { get; set; }
		public int BarIndex { get; set; } = -1;
	}

	private sealed class StructureEvent
	{
		public int StartBar { get; init; }
		public int EndBar { get; init; }
		public decimal Price { get; init; }
		public Bias Direction { get; init; }
		public StructureTag Tag { get; init; }
		public StructureScope Scope { get; init; }
		public Color Color { get; init; }
	}

	private sealed class OrderBlockZone
	{
		public decimal BarHigh { get; init; }
		public decimal BarLow { get; init; }
		public int StartBar { get; init; }
		public int CreatedBar { get; init; }
		public Bias Bias { get; init; }
		public StructureScope Scope { get; init; }
		public bool Mitigated { get; set; }
		public int MitigatedBar { get; set; } = -1;
	}

	private sealed class FvgZone
	{
		public decimal Top { get; init; }
		public decimal Bottom { get; init; }
		public decimal Middle => (Top + Bottom) / 2m;
		public int StartBar { get; init; }
		public int EndBar { get; set; }
		public int CreatedBar { get; init; }
		public Bias Bias { get; init; }
		public bool Mitigated { get; set; }
		public int MitigatedBar { get; set; } = -1;
	}

	private sealed class EqualLevel
	{
		public int StartBar { get; init; }
		public int EndBar { get; init; }
		public decimal StartPrice { get; init; }
		public decimal EndPrice { get; init; }
		public bool IsHigh { get; init; }
	}

	private sealed class PremiumDiscountZone
	{
		public string Text { get; init; }
		public decimal Top { get; init; }
		public decimal Bottom { get; init; }
		public decimal LabelPrice { get; init; }
		public int StartBar { get; init; }
		public Color Color { get; init; }
	}

	private sealed class SwingLabelEvent
	{
		public int Bar { get; init; }
		public decimal Price { get; init; }
		public string Text { get; init; }
		public bool Above { get; init; }
		public Color Color { get; init; }
	}

	private sealed class StructureDetectorState
	{
		public int Leg { get; set; } = BearishLeg;
	}

	private sealed class TrailingExtremesState
	{
		public decimal Top { get; set; }
		public decimal Bottom { get; set; }
		public bool HasTop { get; set; }
		public bool HasBottom { get; set; }
		public int BarIndex { get; set; } = -1;
		public int LastTopBar { get; set; } = -1;
		public int LastBottomBar { get; set; } = -1;
	}

	private sealed class AggregatedBar
	{
		public DateTime Bucket { get; init; }
		public int StartBar { get; init; }
		public int EndBar { get; set; }
		public decimal Open { get; init; }
		public decimal High { get; set; }
		public decimal Low { get; set; }
		public decimal Close { get; set; }
	}

	private sealed class MtfTracker
	{
		public MtfTracker(string code, string highLabel, string lowLabel)
		{
			Code = code;
			HighLabel = highLabel;
			LowLabel = lowLabel;
		}

		public string Code { get; }
		public string HighLabel { get; }
		public string LowLabel { get; }
		public bool HasCurrent { get; set; }
		public bool HasPrevious { get; set; }
		public DateTime CurrentBucket { get; set; }
		public decimal CurrentHigh { get; set; }
		public decimal CurrentLow { get; set; }
		public int CurrentHighBar { get; set; }
		public int CurrentLowBar { get; set; }
		public decimal PreviousHigh { get; set; }
		public decimal PreviousLow { get; set; }
		public int PreviousHighBar { get; set; }
		public int PreviousLowBar { get; set; }

		public void Reset()
		{
			HasCurrent = false;
			HasPrevious = false;
			CurrentBucket = default;
			CurrentHigh = 0m;
			CurrentLow = 0m;
			CurrentHighBar = -1;
			CurrentLowBar = -1;
			PreviousHigh = 0m;
			PreviousLow = 0m;
			PreviousHighBar = -1;
			PreviousLowBar = -1;
		}
	}

	private sealed class MtfLevel
	{
		public string Label { get; init; }
		public decimal Price { get; init; }
		public int StartBar { get; init; }
		public bool IsHigh { get; init; }
		public VisualLineStyle Style { get; init; }
		public Color Color { get; init; }
	}

	private sealed class RenderSnapshot
	{
		public static readonly RenderSnapshot Empty = new();

		public StructureEvent[] StructureEvents { get; init; } = Array.Empty<StructureEvent>();
		public SwingLabelEvent[] SwingLabels { get; init; } = Array.Empty<SwingLabelEvent>();
		public OrderBlockZone[] InternalOrderBlocks { get; init; } = Array.Empty<OrderBlockZone>();
		public OrderBlockZone[] SwingOrderBlocks { get; init; } = Array.Empty<OrderBlockZone>();
		public FvgZone[] FairValueGaps { get; init; } = Array.Empty<FvgZone>();
		public EqualLevel[] EqualLevels { get; init; } = Array.Empty<EqualLevel>();
		public MtfLevel[] MtfLevels { get; init; } = Array.Empty<MtfLevel>();
		public PremiumDiscountZone[] PremiumDiscountZones { get; init; } = Array.Empty<PremiumDiscountZone>();
		public ProfileSnapshot VolumeProfile { get; init; }
		public decimal TrailingTop { get; init; }
		public decimal TrailingBottom { get; init; }
		public bool HasTrailingTop { get; init; }
		public bool HasTrailingBottom { get; init; }
		public int LastTopBar { get; init; } = -1;
		public int LastBottomBar { get; init; } = -1;
		public int SwingTrendBias { get; init; }
		public string LastSignal { get; init; } = "无";
		public string CurrentPriceZone { get; init; } = "未确认";
	}

	private sealed class BoundedKeySet
	{
		private readonly int _capacity;
		private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
		private readonly Queue<string> _insertionOrder = new();

		public BoundedKeySet(int capacity)
		{
			_capacity = Math.Max(1, capacity);
		}

		public bool Add(string key)
		{
			if (!_keys.Add(key))
				return false;

			_insertionOrder.Enqueue(key);

			while (_keys.Count > _capacity)
				_keys.Remove(_insertionOrder.Dequeue());

			return true;
		}

		public void Clear()
		{
			_keys.Clear();
			_insertionOrder.Clear();
		}
	}

	private readonly record struct FontCacheKey(string Family, int Points, FontStyle Style);
	private readonly record struct PenCacheKey(int Argb, int Width);

	#endregion

	#region 状态变量区域

	private enum Bias
	{
		Neutral = 0,
		Bullish = 1,
		Bearish = -1
	}

	private enum StructureTag
	{
		Bos,
		Choch
	}

	private enum StructureScope
	{
		Internal,
		Swing
	}

	#endregion

	#region OnCalculate

	protected override void OnCalculate(int bar, decimal value)
	{
		if (bar == 0)
			ResetState();

		var candle = GetCandle(bar);

		if (candle is null)
			return;

		var open = candle.Open;
		var high = candle.High;
		var low = candle.Low;
		var close = candle.Close;
		var time = candle.Time;

		UpdateSeriesCache(bar, open, high, low, close, time);
		UpdateTrendCandleColor(bar);

		if (ShowStrongWeakHighLow || ShowSwingZones)
			UpdateTrailingExtremes(bar);

		if (ShowFairValueGaps)
			UpdateFvg(bar, high, low);

		DetectSwingStructure(bar);
		DetectInternalStructure(bar);

		if (ShowEqualHighsLows)
			DetectEqualHighLow(bar);

		DetectBosChoch(bar, open, high, low, close);
		DetectOrderBlocks(bar);

		if (ShowInternalOrderBlocks)
			UpdateOrderBlocks(bar, StructureScope.Internal, high, low, close);

		if (ShowSwingOrderBlocks)
			UpdateOrderBlocks(bar, StructureScope.Swing, high, low, close);

		if (ShowFairValueGaps)
			DetectFvg(bar, time, open, high, low, close);

		UpdatePremiumDiscountZones(bar);
		UpdateMtfLevels(bar);
		UpdateDashboardPriceZone(bar);

		if (bar >= CurrentBar - 1)
			TryPublishRenderSnapshot(bar);
	}

	#endregion

	#region 结构识别函数

	private void DetectInternalStructure(int bar)
	{
		DetectCurrentStructure(bar, InternalLength, false, true);
	}

	private void DetectSwingStructure(int bar)
	{
		DetectCurrentStructure(bar, SwingLength, false, false);
	}

	private void DetectBosChoch(int bar, decimal open, decimal high, decimal low, decimal close)
	{
		if (ShowInternalStructure || ShowInternalOrderBlocks || ShowTrendCandles)
			DetectBosChoch(bar, true, open, high, low, close);

		if (ShowSwingStructure || ShowSwingOrderBlocks || ShowStrongWeakHighLow)
			DetectBosChoch(bar, false, open, high, low, close);
	}

	private void DetectCurrentStructure(int bar, int size, bool equalHighLow, bool internalStructure)
	{
		var detector = equalHighLow ? _equalDetector : internalStructure ? _internalDetector : _swingDetector;
		var legResult = CalculateLeg(bar, size, detector);

		if (!legResult.NewPivot)
			return;

		var pivotBar = bar - size;

		if (pivotBar < 0 || pivotBar >= _highs.Count)
			return;

		if (legResult.PivotLow)
		{
			var pivot = equalHighLow ? _equalLow : internalStructure ? _internalLow : _swingLow;
			var level = _lows[pivotBar];

			if (equalHighLow && IsEqualLevel(pivot, level, bar))
				AddEqualLevel(pivot, level, pivotBar, false);

			UpdatePivot(pivot, level, pivotBar);

			if (!equalHighLow && !internalStructure)
			{
				_trailing.Bottom = pivot.CurrentLevel;
				_trailing.HasBottom = true;
				_trailing.BarIndex = pivot.BarIndex;
				_trailing.LastBottomBar = pivot.BarIndex;

				if (ShowSwingPoints && pivot.HasLast)
				{
					var text = pivot.CurrentLevel < pivot.LastLevel ? "LL" : "HL";
					AddSwingLabel(pivot.BarIndex, pivot.CurrentLevel, text, false, ResolveSwingBullColor());
				}
			}
		}
		else
		{
			var pivot = equalHighLow ? _equalHigh : internalStructure ? _internalHigh : _swingHigh;
			var level = _highs[pivotBar];

			if (equalHighLow && IsEqualLevel(pivot, level, bar))
				AddEqualLevel(pivot, level, pivotBar, true);

			UpdatePivot(pivot, level, pivotBar);

			if (!equalHighLow && !internalStructure)
			{
				_trailing.Top = pivot.CurrentLevel;
				_trailing.HasTop = true;
				_trailing.BarIndex = pivot.BarIndex;
				_trailing.LastTopBar = pivot.BarIndex;

				if (ShowSwingPoints && pivot.HasLast)
				{
					var text = pivot.CurrentLevel > pivot.LastLevel ? "HH" : "LH";
					AddSwingLabel(pivot.BarIndex, pivot.CurrentLevel, text, true, ResolveSwingBearColor());
				}
			}
		}
	}

	private void DetectBosChoch(int bar, bool internalStructure, decimal open, decimal high, decimal low, decimal close)
	{
		if (bar <= 0)
			return;

		var highPivot = internalStructure ? _internalHigh : _swingHigh;
		var lowPivot = internalStructure ? _internalLow : _swingLow;
		var scope = internalStructure ? StructureScope.Internal : StructureScope.Swing;
		var bullishExtraCondition = true;
		var bearishExtraCondition = true;

		if (internalStructure)
		{
			var upperWickLike = high - Math.Max(close, open);
			var sourceConfluenceLower = Math.Min(close, open - low);
			var bullishBar = upperWickLike > sourceConfluenceLower;
			var bearishBar = upperWickLike < sourceConfluenceLower;

			bullishExtraCondition = _internalHigh.HasCurrent && _swingHigh.HasCurrent && _internalHigh.CurrentLevel != _swingHigh.CurrentLevel && (!InternalConfluenceFilter || bullishBar);
			bearishExtraCondition = _internalLow.HasCurrent && _swingLow.HasCurrent && _internalLow.CurrentLevel != _swingLow.CurrentLevel && (!InternalConfluenceFilter || bearishBar);
		}

		if (highPivot.HasCurrent && !highPivot.Crossed && bullishExtraCondition && CrossesAbove(bar, highPivot.CurrentLevel))
		{
			var previousBias = internalStructure ? _internalTrendBias : _swingTrendBias;
			var tag = previousBias == (int)Bias.Bearish ? StructureTag.Choch : StructureTag.Bos;

			highPivot.Crossed = true;

			if (internalStructure)
				_internalTrendBias = (int)Bias.Bullish;
			else
				_swingTrendBias = (int)Bias.Bullish;

			_lastSignal = tag == StructureTag.Choch ? "看涨 CHOCH" : "看涨 BOS";

			if (ShouldDisplayStructure(internalStructure, Bias.Bullish, tag))
				AddStructureEvent(highPivot, bar, Bias.Bullish, tag, scope);

			if ((internalStructure && ShowInternalOrderBlocks) || (!internalStructure && ShowSwingOrderBlocks))
				StoreOrderBlock(highPivot, internalStructure, Bias.Bullish, bar);
		}

		if (lowPivot.HasCurrent && !lowPivot.Crossed && bearishExtraCondition && CrossesBelow(bar, lowPivot.CurrentLevel))
		{
			var previousBias = internalStructure ? _internalTrendBias : _swingTrendBias;
			var tag = previousBias == (int)Bias.Bullish ? StructureTag.Choch : StructureTag.Bos;

			lowPivot.Crossed = true;

			if (internalStructure)
				_internalTrendBias = (int)Bias.Bearish;
			else
				_swingTrendBias = (int)Bias.Bearish;

			_lastSignal = tag == StructureTag.Choch ? "看跌 CHOCH" : "看跌 BOS";

			if (ShouldDisplayStructure(internalStructure, Bias.Bearish, tag))
				AddStructureEvent(lowPivot, bar, Bias.Bearish, tag, scope);

			if ((internalStructure && ShowInternalOrderBlocks) || (!internalStructure && ShowSwingOrderBlocks))
				StoreOrderBlock(lowPivot, internalStructure, Bias.Bearish, bar);
		}
	}

	#endregion

	#region OB函数

	private void DetectOrderBlocks(int bar)
	{
		TrimOrderBlocks(_internalOrderBlocks);
		TrimOrderBlocks(_swingOrderBlocks);
	}

	private void UpdateOrderBlocks(int bar, StructureScope scope, decimal high, decimal low, decimal close)
	{
		var blocks = scope == StructureScope.Internal ? _internalOrderBlocks : _swingOrderBlocks;

		for (var i = blocks.Count - 1; i >= 0; i--)
		{
			var block = blocks[i];

			if (block.Mitigated)
				continue;

			var bearishSource = OrderBlockMitigationMethod == MitigationMethod.Close ? close : high;
			var bullishSource = OrderBlockMitigationMethod == MitigationMethod.Close ? close : low;
			var crossed =
				block.Bias == Bias.Bearish && bearishSource > block.BarHigh
				|| block.Bias == Bias.Bullish && bullishSource < block.BarLow;

			if (!crossed)
				continue;

			_lastSignal = block.Bias == Bias.Bullish ? "看涨 OB 失效" : "看跌 OB 失效";

			if (OrderBlockMitigationAction == MitigationAction.Delete)
			{
				blocks.RemoveAt(i);
				continue;
			}

			block.Mitigated = true;
			block.MitigatedBar = bar;
		}
	}

	private void StoreOrderBlock(SwingPoint pivot, bool internalStructure, Bias bias, int bar)
	{
		if (!ShowOrderBlocks)
			return;

		if (internalStructure && !ShowInternalOrderBlocks || !internalStructure && !ShowSwingOrderBlocks)
			return;

		var from = Clamp(pivot.BarIndex, 0, Math.Max(0, bar - 1));
		var to = Math.Max(from, bar - 1);

		if (_parsedHighs.Count <= to || _parsedLows.Count <= to)
			return;

		var key = $"OB:{(internalStructure ? "I" : "S")}:{bias}:{pivot.BarIndex}:{bar}:{pivot.CurrentLevel.ToString(CultureInfo.InvariantCulture)}";

		if (!_createdOrderBlockKeys.Add(key))
			return;

		var parsedIndex = from;

		if (bias == Bias.Bearish)
		{
			var max = _parsedHighs[from];

			for (var i = from + 1; i <= to; i++)
			{
				if (_parsedHighs[i] <= max)
					continue;

				max = _parsedHighs[i];
				parsedIndex = i;
			}
		}
		else
		{
			var min = _parsedLows[from];

			for (var i = from + 1; i <= to; i++)
			{
				if (_parsedLows[i] >= min)
					continue;

				min = _parsedLows[i];
				parsedIndex = i;
			}
		}

		var orderBlock = new OrderBlockZone
		{
			BarHigh = _parsedHighs[parsedIndex],
			BarLow = _parsedLows[parsedIndex],
			StartBar = parsedIndex,
			CreatedBar = bar,
			Bias = bias,
			Scope = internalStructure ? StructureScope.Internal : StructureScope.Swing
		};

		var blocks = internalStructure ? _internalOrderBlocks : _swingOrderBlocks;
		blocks.Insert(0, orderBlock);
		TrimOrderBlocks(blocks);
		_lastSignal = bias == Bias.Bullish ? "看涨 OB" : "看跌 OB";
	}

	#endregion

	#region FVG函数

	private void DetectFvg(int bar, DateTime time, decimal open, decimal high, decimal low, decimal close)
	{
		if (!ShowFairValueGaps || bar < 2)
			return;

		var bucket = GetTimeframeBucket(time, FairValueGapsTimeframe);

		if (!_hasCurrentFvgBar)
		{
			StartCurrentFvgBar(bucket, bar, open, high, low, close);
			return;
		}

		if (bucket == _currentFvgBucket)
		{
			UpdateCurrentFvgBar(bar, high, low, close);
			return;
		}

		var previousAggregatedBar = _currentFvgBar;
		StartCurrentFvgBar(bucket, bar, open, high, low, close);

		if (!_completedFvgBars.TryAdd(previousAggregatedBar))
			return;

		if (_completedFvgBars.Count < 2)
			return;

		var last = _completedFvgBars[^1];
		var last2 = _completedFvgBars[^2];

		if (last.Open == 0)
			return;

		var barDeltaPercent = (last.Close - last.Open) / (last.Open * 100m);
		_fvgDeltaCum += Math.Abs(barDeltaPercent);

		var threshold = FairValueGapsThreshold ? _fvgDeltaCum / Math.Max(1, bar) * 2m : 0m;
		var bullish = _currentFvgBar.Low > last2.High && last.Close > last2.High && barDeltaPercent > threshold;
		var bearish = _currentFvgBar.High < last2.Low && last.Close < last2.Low && -barDeltaPercent > threshold;
		var atr = GetAtr(bar);

		if (FairValueGapMinAtrMultiplier > 0m && atr.HasValue)
		{
			var minSize = atr.Value * FairValueGapMinAtrMultiplier;
			bullish = bullish && Math.Abs(_currentFvgBar.Low - last2.High) >= minSize;
			bearish = bearish && Math.Abs(last2.Low - _currentFvgBar.High) >= minSize;
		}
		else if (FairValueGapMinAtrMultiplier > 0m)
		{
			bullish = false;
			bearish = false;
		}

		if (bullish)
			AddFvg(last.StartBar, bar, _currentFvgBar.Low, last2.High, Bias.Bullish);

		if (bearish)
			AddFvg(last.StartBar, bar, _currentFvgBar.High, last2.Low, Bias.Bearish);
	}

	private readonly CompletedFvgBars _completedFvgBars = new();

	private void UpdateFvg(int bar, decimal high, decimal low)
	{
		for (var i = _fairValueGaps.Count - 1; i >= 0; i--)
		{
			var gap = _fairValueGaps[i];

			if (gap.Mitigated)
				continue;

			var mitigated =
				gap.Bias == Bias.Bullish && low < gap.Bottom
				|| gap.Bias == Bias.Bearish && high > gap.Top;

			if (!mitigated)
				continue;

			_lastSignal = gap.Bias == Bias.Bullish ? "看涨 FVG 回补" : "看跌 FVG 回补";

			if (FairValueGapMitigationAction == MitigationAction.Delete)
			{
				_fairValueGaps.RemoveAt(i);
				continue;
			}

			gap.Mitigated = true;
			gap.MitigatedBar = bar;

			if (FairValueGapMitigationAction == MitigationAction.StopExtend)
				gap.EndBar = bar;
		}
	}

	private void AddFvg(int leftBar, int currentBar, decimal top, decimal bottom, Bias bias)
	{
		var high = Math.Max(top, bottom);
		var low = Math.Min(top, bottom);
		var key = $"FVG:{bias}:{leftBar}:{currentBar}:{high.ToString(CultureInfo.InvariantCulture)}:{low.ToString(CultureInfo.InvariantCulture)}";

		if (!_createdFvgKeys.Add(key))
			return;

		_fairValueGaps.Insert(0, new FvgZone
		{
			Top = high,
			Bottom = low,
			StartBar = leftBar,
			EndBar = currentBar + FairValueGapsExtend,
			CreatedBar = currentBar,
			Bias = bias
		});

		while (_fairValueGaps.Count > MaxFairValueGapCount)
			_fairValueGaps.RemoveAt(_fairValueGaps.Count - 1);

		_lastSignal = bias == Bias.Bullish ? "看涨 FVG" : "看跌 FVG";
	}

	#endregion

	#region EQH/EQL函数

	private void DetectEqualHighLow(int bar)
	{
		DetectCurrentStructure(bar, EqualHighsLowsLength, true, false);
	}

	private bool IsEqualLevel(SwingPoint pivot, decimal level, int bar)
	{
		if (!pivot.HasCurrent)
			return false;

		var tolerance = EqualUseAtrThreshold
			? GetAtr(bar) * EqualHighsLowsThreshold
			: (InstrumentInfo?.TickSize ?? 1m) * EqualTickThreshold;

		return tolerance.HasValue && Math.Abs(pivot.CurrentLevel - level) < tolerance.Value;
	}

	private void AddEqualLevel(SwingPoint pivot, decimal level, int pivotBar, bool equalHigh)
	{
		var key = $"EQ:{equalHigh}:{pivot.BarIndex}:{pivotBar}:{level.ToString(CultureInfo.InvariantCulture)}";

		if (!_createdEqualKeys.Add(key))
			return;

		if (Mode == DisplayMode.Present)
			_equalLevels.RemoveAll(x => x.IsHigh == equalHigh);

		_equalLevels.Insert(0, new EqualLevel
		{
			StartBar = pivot.BarIndex,
			EndBar = pivotBar,
			StartPrice = pivot.CurrentLevel,
			EndPrice = level,
			IsHigh = equalHigh
		});

		while (_equalLevels.Count > MaxRenderedObjectsHardLimit)
			_equalLevels.RemoveAt(_equalLevels.Count - 1);

		_lastSignal = equalHigh ? "EQH 等高" : "EQL 等低";
	}

	#endregion

	#region Premium/Discount函数

	private void UpdatePremiumDiscountZones(int bar)
	{
		_premiumDiscountZones.Clear();

		if (!ShowSwingZones)
			return;

		if (!_trailing.HasTop || !_trailing.HasBottom || _trailing.Top <= _trailing.Bottom)
			return;

		var top = _trailing.Top;
		var bottom = _trailing.Bottom;
		var range = new ProfileRange(bottom, top);
		var startBar = Math.Max(0, _trailing.BarIndex);

		_premiumDiscountZones.Add(new PremiumDiscountZone
		{
			Text = "Premium 高估区",
			Top = top,
			Bottom = range.PremiumBottom,
			LabelPrice = top,
			StartBar = startBar,
			Color = ResolvePremiumColor()
		});

		_premiumDiscountZones.Add(new PremiumDiscountZone
		{
			Text = "Equilibrium 均衡区",
			Top = range.EquilibriumTop,
			Bottom = range.EquilibriumBottom,
			LabelPrice = (top + bottom) / 2m,
			StartBar = startBar,
			Color = EquilibriumZoneColor
		});

		_premiumDiscountZones.Add(new PremiumDiscountZone
		{
			Text = "Discount 折价区",
			Top = range.DiscountTop,
			Bottom = bottom,
			LabelPrice = bottom,
			StartBar = startBar,
			Color = ResolveDiscountColor()
		});
	}

	#endregion

	#region 绘图函数

	protected override void OnRender(RenderContext context, DrawingLayouts layout)
	{
		if (ChartInfo?.PriceChartContainer is null || CurrentBar <= 0)
			return;

		var snapshot = Volatile.Read(ref _renderSnapshot);
		DrawPremiumDiscount(context, snapshot.PremiumDiscountZones);
		DrawOrderBlocks(context, snapshot);
		DrawFvgs(context, snapshot.FairValueGaps);
		DrawEqualLevels(context, snapshot.EqualLevels);
		DrawStructureLabels(context, snapshot.StructureEvents, snapshot.SwingLabels);
		DrawStrongWeakLevels(context, snapshot);
		DrawMtfLevels(context, snapshot.MtfLevels);

		var dashboardLines = ShowDashboard ? BuildDashboardLines(snapshot) : null;
		var dashboard = dashboardLines is null ? Rectangle.Empty : GetDashboardBounds(dashboardLines.Count);
		if (ShowSwingVolumeProfile && snapshot.VolumeProfile is { } profile)
			DrawSwingVolumeProfile(context, profile, snapshot.PremiumDiscountZones[0].StartBar, dashboard);

		if (dashboardLines is not null)
			DrawDashboard(context, dashboard, dashboardLines);
	}

	private void DrawStructureLabels(RenderContext context, StructureEvent[] structureEvents, SwingLabelEvent[] swingLabels)
	{
		var (first, last) = VisibleRange();
		var minBar = ShowRecentObjectsOnly ? Math.Max(first, last - RecentObjectBars) : first;

		for (var i = structureEvents.Length - 1; i >= 0; i--)
		{
			var structureEvent = structureEvents[i];

			if (structureEvent.EndBar >= minBar && structureEvent.StartBar <= last)
				DrawStructureEvent(context, structureEvent);
		}

		if (!ShowSwingPoints)
			return;

		var topLanes = new Dictionary<int, int>();
		var bottomLanes = new Dictionary<int, int>();

		var selected = 0;
		var lastSelectedIndex = -1;

		for (var i = 0; i < swingLabels.Length && selected < MaxStructureEvents; i++)
		{
			if (swingLabels[i].Bar < minBar || swingLabels[i].Bar > last)
				continue;

			selected++;
			lastSelectedIndex = i;
		}

		var font = GetFont(SwingLabelSize);

		for (var i = lastSelectedIndex; i >= 0; i--)
		{
			var label = swingLabels[i];

			if (label.Bar < minBar || label.Bar > last)
				continue;

			DrawSmallPriceLabel(context, label.Text, label.Bar, label.Price, label.Above, label.Color, label.Above ? topLanes : bottomLanes, font);
		}
	}

	private void DrawOrderBlocks(RenderContext context, RenderSnapshot snapshot)
	{
		if (!ShowOrderBlocks)
			return;

		if (ShowInternalOrderBlocks)
			DrawOrderBlocks(context, snapshot.InternalOrderBlocks, InternalOrderBlocksSize);

		if (ShowSwingOrderBlocks)
			DrawOrderBlocks(context, snapshot.SwingOrderBlocks, SwingOrderBlocksSize);
	}

	private void DrawFvgs(RenderContext context, FvgZone[] fairValueGaps)
	{
		if (!ShowFairValueGaps)
			return;

		var (first, last) = VisibleRange();
		var minBar = ShowRecentObjectsOnly ? Math.Max(first, last - RecentObjectBars) : first;
		var rendered = 0;

		foreach (var gap in fairValueGaps)
		{
			if (rendered >= MaxFairValueGapCount)
				break;

			var endBar = ResolveFvgEndBar(gap, last);

			if (endBar < minBar || gap.StartBar > last + 20)
				continue;

			rendered++;
			DrawFvg(context, gap, endBar);
		}
	}

	private void DrawEqualLevels(RenderContext context, EqualLevel[] equalLevels)
	{
		if (!ShowEqualHighsLows)
			return;

		var (first, last) = VisibleRange();
		var minBar = ShowRecentObjectsOnly ? Math.Max(first, last - RecentObjectBars) : first;
		var rendered = 0;

		foreach (var level in equalLevels)
		{
			if (rendered >= MaxRenderedEqualLevels)
				break;

			if (level.EndBar < minBar || level.StartBar > last)
				continue;

			rendered++;
			DrawEqualLevel(context, level);
		}
	}

	private void DrawPremiumDiscount(RenderContext context, PremiumDiscountZone[] premiumDiscountZones)
	{
		if (!ShowSwingZones || premiumDiscountZones.Length == 0)
			return;

		var (_, last) = VisibleRange();
		var endBar = Math.Max(last, CurrentBar - 1);

		foreach (var zone in premiumDiscountZones)
		{
			var x1 = GetXByBarProjected(zone.StartBar);
			var x2 = GetXByBarProjected(endBar);
			var yTop = ChartInfo.GetYByPrice(zone.Top, false);
			var yBottom = ChartInfo.GetYByPrice(zone.Bottom, false);
			var rect = NormalizeRectangle(x1, yTop, x2, yBottom);

			if (rect.Width <= 1 || rect.Height <= 1)
				continue;

			context.FillRectangle(WithOpacity(zone.Color, ZoneOpacity), rect);

			var font = GetFont(LabelSizeOption.Small);
			var size = context.MeasureString(zone.Text, font);
			var labelRect = new Rectangle(
				Clamp(rect.Right - (int)size.Width - 12, rect.Left + 2, Math.Max(rect.Left + 2, rect.Right - 8)),
				ChartInfo.GetYByPrice(zone.LabelPrice, false) - 10,
				(int)size.Width + 8,
				Math.Max(14, (int)size.Height + 2));

			context.DrawString(zone.Text, font, zone.Color, labelRect);
		}
	}

	private readonly record struct ProfilePixelRow(int Top, int Bottom, decimal Volume, ProfileBand Band, bool ContainsPoc);

	private void DrawSwingVolumeProfile(RenderContext context, ProfileSnapshot profile, int startBar, Rectangle dashboard)
	{
		var (first, last) = VisibleRange();
		if (last < startBar)
			return;

		var region = ChartInfo.PriceChartContainer.Region;
		if (region.Width < 80 || region.Height < 22)
			return;

		var rangeTop = ChartInfo.GetYByPrice(profile.Range.High, false);
		var rangeBottom = ChartInfo.GetYByPrice(profile.Range.Low, false);
		if (rangeBottom < 0 || rangeTop >= region.Height)
			return;

		// Prefer the blank space immediately after the latest candle and leave room near the price axis.
		var preferredWidth = Math.Max(1, region.Width * ProfileWidthPercent / 100);
		var placeNearCandles = ProfilePlacement == VolumeProfilePlacement.AfterLastCandle;
		var axisInset = placeNearCandles ? Clamp(region.Width * 5 / 100, 12, 50) : 8;
		var rightLimit = region.Width - axisInset;
		if (!dashboard.IsEmpty && dashboard.Left >= 64
			&& rangeTop - 20 < dashboard.Bottom && rangeBottom + 20 > dashboard.Top)
			rightLimit = Math.Min(rightLimit, dashboard.Left - 8);
		if (rightLimit < 48)
			return;

		var latestX = GetXByBarProjected(CurrentBar - 1);
		var latestIsVisible = last >= CurrentBar - 1;
		var firstBlankX = placeNearCandles && latestIsVisible ? Clamp(latestX + 14, 4, rightLimit) : rightLimit;
		var available = rightLimit - firstBlankX;
		var useBlankSpace = available >= Math.Min(preferredWidth, 54);
		var maxWidth = Math.Min(preferredWidth, useBlankSpace ? available : rightLimit - 4);
		var right = useBlankSpace ? firstBlankX + maxWidth : rightLimit;

		if (profile.Poc is not decimal poc)
		{
			DrawProfileLabel(context, "VP 暂无逐价成交量", right, Math.Max(0, rangeTop), ProfilePocColor);
			return;
		}

		Span<ProfilePixelRow> rows = stackalloc ProfilePixelRow[profile.Rows.Length];
		var rowCount = 0;
		var maxRowVolume = profile.MaxRowVolume;
		for (var i = profile.Rows.Length - 1; i >= 0; i--)
		{
			var row = profile.Rows[i];
			if (row.Volume == 0)
				continue;

			var yTop = ChartInfo.GetYByPrice(row.High, false);
			var yBottom = ChartInfo.GetYByPrice(row.Low, false);
			if (yBottom < 0 || yTop >= region.Height)
				continue;

			yTop = Clamp(yTop, 0, region.Height - 1);
			yBottom = Clamp(yBottom, yTop + 1, region.Height);
			var containsPoc = poc >= row.Low && (poc < row.High || (i == profile.Rows.Length - 1 && poc == row.High));
			var projected = new ProfilePixelRow(yTop, yBottom, row.Volume, row.Band, containsPoc);
			if (rowCount > 0 && yTop < rows[rowCount - 1].Bottom)
			{
				// Aggregate subpixel bins at the same screen position so zooming out doesn't stack translucent bars.
				var previous = rows[rowCount - 1];
				projected = new ProfilePixelRow(previous.Top, Math.Max(previous.Bottom, yBottom),
					previous.Volume + row.Volume, previous.Band == row.Band ? row.Band : ProfileBand.Neutral,
					previous.ContainsPoc || containsPoc);
				rows[rowCount - 1] = projected;
			}
			else
			{
				rows[rowCount++] = projected;
			}

			maxRowVolume = Math.Max(maxRowVolume, projected.Volume);
		}

		if (ProfileOpacity > 0)
		{
			context.DrawLine(GetPen(ProfileGuide, 1), right, Clamp(rangeTop, 0, region.Height - 1),
				right, Clamp(rangeBottom, 0, region.Height - 1));
			foreach (var row in rows[..rowCount])
			{
				var width = Math.Max(1, (int)Math.Round(maxWidth * (row.Volume / maxRowVolume)));
				var color = ProfileColor;
				if (ProfileUseZoneColors)
				{
					color = row.Band switch
					{
						ProfileBand.Premium => ResolvePremiumColor(),
						ProfileBand.Discount => DiscountZoneColor,
						ProfileBand.Equilibrium => EquilibriumZoneColor,
						_ => color
					};
				}

				if (ProfileHighlightPoc && row.ContainsPoc)
					color = ProfilePocColor;

				var height = Math.Max(1, row.Bottom - row.Top - ProfileRowGap);
				context.FillRectangle(WithOpacity(color, ProfileOpacity),
					new Rectangle(right - width, row.Top, width, height));
			}
		}

		var y = ChartInfo.GetYByPrice(poc, false);
		if (y < 0 || y >= region.Height)
			return;

		var left = right - maxWidth;
		if (ProfileExtendPocLeft)
			left = Math.Min(left, Math.Max(0, GetXByBarProjected(Math.Max(startBar, first))));
		DrawStyledLine(context, GetPen(ProfilePocColor, ProfilePocLineWidth), left, y, right, y, ProfilePocLineStyle);
		if (!ProfileShowPocLabel)
			return;

		var text = $"POC {poc.ToString("0.############################", CultureInfo.InvariantCulture)}";
		if (profile.MissingPriceLevels)
			text += " · 部分数据";
		DrawProfileLabel(context, text, right, y < 22 ? y + 3 : y - 21, ProfilePocColor);
	}

	private void DrawProfileLabel(RenderContext context, string text, int right, int top, Color color)
	{
		var font = GetFont(LabelSizeOption.Tiny);
		var width = Math.Min(right - 4, context.MeasureString(text, font).Width + 12);
		var label = new Rectangle(right - width, Clamp(top, 0, ChartInfo.PriceChartContainer.Region.Height - 18), width, 18);
		context.FillRectangle(ProfileLabelBackground, label);
		context.DrawString(text, font, color, label, _centerFormat);
	}

	private Rectangle GetDashboardBounds(int lineCount)
	{
		var region = ChartInfo.PriceChartContainer.Region;
		var lineHeight = Math.Max(18, DashboardFontSize + 8);
		var height = lineHeight * lineCount + 14;
		var width = Math.Min(DashboardWidth, Math.Max(180, region.Width - DashboardXOffset * 2));
		var x = Math.Max(4, region.Width - width - DashboardXOffset);
		var y = Math.Max(4, DashboardYOffset);
		return new Rectangle(x, y, width, height);
	}

	private void DrawDashboard(RenderContext context, Rectangle panel, List<DashboardLine> lines)
	{
		var font = GetDashboardFont();
		var lineHeight = Math.Max(18, DashboardFontSize + 8);

		context.FillRectangle(WithOpacity(Color.Black, DashboardOpacity), panel);
		context.DrawRectangle(GetPen(WithOpacity(Color.White, 35), 1), panel);

		var textY = panel.Y + 7;

		foreach (var line in lines)
		{
			var color = line.Kind switch
			{
				DashboardLineKind.Bullish => ResolveSwingBullColor(),
				DashboardLineKind.Bearish => ResolveSwingBearColor(),
				DashboardLineKind.Warning => Color.FromArgb(255, 255, 210, 80),
				_ => Color.White
			};

			context.DrawString(line.Text, font, color, new Rectangle(panel.X + 10, textY, panel.Width - 20, lineHeight), _leftFormat);
			textY += lineHeight;
		}
	}

	private void DrawOrderBlocks(RenderContext context, OrderBlockZone[] blocks, int maxCount)
	{
		var (first, last) = VisibleRange();
		var minBar = ShowRecentObjectsOnly ? Math.Max(first, last - RecentObjectBars) : first;
		var rendered = 0;

		foreach (var block in blocks)
		{
			if (rendered >= maxCount)
				break;

			var endBar = ResolveOrderBlockEndBar(block, last);

			if (endBar < minBar || block.StartBar > last + 20)
				continue;

			rendered++;
			DrawOrderBlock(context, block, endBar);
		}
	}

	private void DrawOrderBlock(RenderContext context, OrderBlockZone block, int endBar)
	{
		var x1 = GetXByBarProjected(block.StartBar);
		var x2 = GetXByBarProjected(Math.Max(block.StartBar + 1, endBar));
		var yTop = ChartInfo.GetYByPrice(block.BarHigh, false);
		var yBottom = ChartInfo.GetYByPrice(block.BarLow, false);
		var rect = NormalizeRectangle(x1, yTop, x2, yBottom);

		if (rect.Width <= 1 || rect.Height <= 1)
			return;

		var sourceColor = ResolveOrderBlockColor(block);
		var fill = block.Mitigated && OrderBlockMitigationAction == MitigationAction.Gray
			? WithOpacity(Color.Gray, Math.Max(8, OrderBlockOpacity))
			: WithOpacity(sourceColor, block.Mitigated ? Math.Max(5, OrderBlockOpacity / 3) : OrderBlockOpacity);

		context.FillRectangle(fill, rect);

		if (OrderBlockBorderWidth > 0 && block.Scope == StructureScope.Swing)
			context.DrawRectangle(GetPen(WithOpacity(sourceColor, 60), OrderBlockBorderWidth), rect);

		var text = block.Bias == Bias.Bullish ? "看涨 OB" : "看跌 OB";
		var font = GetFont(block.Scope == StructureScope.Internal ? LabelSizeOption.Tiny : LabelSizeOption.Small);
		DrawCenteredZoneText(context, text, rect, font, sourceColor);
	}

	private void DrawFvg(RenderContext context, FvgZone gap, int endBar)
	{
		var x1 = GetXByBarProjected(gap.StartBar);
		var x2 = GetXByBarProjected(Math.Max(gap.StartBar + 1, endBar));
		var yTop = ChartInfo.GetYByPrice(gap.Top, false);
		var yMid = ChartInfo.GetYByPrice(gap.Middle, false);
		var yBottom = ChartInfo.GetYByPrice(gap.Bottom, false);
		var fullRect = NormalizeRectangle(x1, yTop, x2, yBottom);

		if (fullRect.Width <= 1 || fullRect.Height <= 1)
			return;

		var baseColor = ResolveFvgColor(gap);
		var fillColor = gap.Mitigated && FairValueGapMitigationAction == MitigationAction.Gray
			? WithOpacity(Color.Gray, Math.Max(8, FairValueGapOpacity))
			: WithOpacity(baseColor, gap.Mitigated ? Math.Max(5, FairValueGapOpacity / 3) : FairValueGapOpacity);

		var topHalf = NormalizeRectangle(x1, yTop, x2, yMid);
		var bottomHalf = NormalizeRectangle(x1, yMid, x2, yBottom);

		context.FillRectangle(fillColor, topHalf);
		context.FillRectangle(fillColor, bottomHalf);
		DrawStyledLine(context, GetPen(WithOpacity(baseColor, 65), 1), x1, yMid, x2, yMid, VisualLineStyle.Dotted);
		context.DrawRectangle(GetPen(WithOpacity(baseColor, 45), 1), fullRect);

		var text = gap.Bias == Bias.Bullish ? "看涨 FVG" : "看跌 FVG";
		DrawCenteredZoneText(context, text, fullRect, GetFont(LabelSizeOption.Tiny), baseColor);
	}

	private void DrawEqualLevel(RenderContext context, EqualLevel level)
	{
		var x1 = GetXByBarProjected(level.StartBar);
		var x2 = GetXByBarProjected(Math.Max(level.StartBar + 1, level.EndBar));
		var y1 = ChartInfo.GetYByPrice(level.StartPrice, false);
		var y2 = ChartInfo.GetYByPrice(level.EndPrice, false);
		var color = level.IsHigh ? ResolveSwingBearColor() : ResolveSwingBullColor();
		var pen = GetPen(color, Math.Max(1, LineWidth));

		DrawStyledLine(context, pen, x1, y1, x2, y2, VisualLineStyle.Dotted);

		var text = level.IsHigh ? "EQH 等高" : "EQL 等低";
		var font = GetFont(EqualLabelSize);
		var size = context.MeasureString(text, font);
		var labelX = Math.Min(x1, x2) + Math.Max(2, (Math.Abs(x2 - x1) - (int)size.Width) / 2);
		var labelY = level.IsHigh ? Math.Min(y1, y2) - 16 : Math.Max(y1, y2) + 3;
		var rect = new Rectangle(labelX, labelY, (int)size.Width + 8, Math.Max(14, (int)size.Height + 2));

		context.DrawString(text, font, color, rect);
	}

	private void DrawStructureEvent(RenderContext context, StructureEvent structureEvent)
	{
		var x1 = GetXByBarProjected(structureEvent.StartBar);
		var x2 = GetXByBarProjected(Math.Max(structureEvent.StartBar + 1, structureEvent.EndBar));
		var y = ChartInfo.GetYByPrice(structureEvent.Price, false);
		var left = Math.Min(x1, x2);
		var right = Math.Max(x1, x2);

		if (right - left < 18)
		{
			left -= 18;
			right += 18;
		}

		var style = structureEvent.Scope == StructureScope.Internal ? VisualLineStyle.Dashed : VisualLineStyle.Solid;
		var pen = GetPen(structureEvent.Color, Math.Max(1, LineWidth));
		DrawStyledLine(context, pen, left, y, right, y, style);

		var text = StructureEventText(structureEvent.Direction, structureEvent.Tag);
		var font = GetFont(structureEvent.Scope == StructureScope.Internal ? InternalLabelSize : SwingLabelSize);
		var size = context.MeasureString(text, font);
		var labelX = left + Math.Max(2, (right - left - (int)size.Width) / 2);
		var labelY = structureEvent.Direction == Bias.Bullish ? y - 18 : y + 3;
		var rect = new Rectangle(labelX, labelY, (int)size.Width + 8, Math.Max(14, (int)size.Height + 2));

		context.DrawString(text, font, structureEvent.Color, rect);
	}

	private void DrawStrongWeakLevels(RenderContext context, RenderSnapshot snapshot)
	{
		if (!ShowStrongWeakHighLow || !snapshot.HasTrailingTop || !snapshot.HasTrailingBottom)
			return;

		var (_, last) = VisibleRange();
		var rightBar = Math.Max(last, CurrentBar - 1);

		if (snapshot.LastTopBar >= 0)
		{
			var text = snapshot.SwingTrendBias == (int)Bias.Bearish ? "强高点 Strong High" : "弱高点 Weak High";
			DrawRightExtendedLevel(context, snapshot.TrailingTop, snapshot.LastTopBar, rightBar, text, ResolveSwingBearColor(), true);
		}

		if (snapshot.LastBottomBar >= 0)
		{
			var text = snapshot.SwingTrendBias == (int)Bias.Bullish ? "强低点 Strong Low" : "弱低点 Weak Low";
			DrawRightExtendedLevel(context, snapshot.TrailingBottom, snapshot.LastBottomBar, rightBar, text, ResolveSwingBullColor(), false);
		}
	}

	private void DrawMtfLevels(RenderContext context, MtfLevel[] mtfLevels)
	{
		foreach (var level in mtfLevels)
			DrawRightExtendedLevel(context, level.Price, level.StartBar, Math.Max(CurrentBar - 1, LastVisibleBarNumber), level.Label, level.Color, level.IsHigh, level.Style);
	}

	#endregion

	#region 工具函数

	private ProfileSnapshot UpdateSwingVolumeProfile(int bar)
	{
		if (!ShowSwingVolumeProfile || _premiumDiscountZones.Count == 0)
			return null;

		var startBar = _premiumDiscountZones[0].StartBar;
		var lastClosedBar = bar - 1;
		if (lastClosedBar < startBar)
			return null;

		if (startBar != _profileStartBar || lastClosedBar < _profileLastClosedBar)
		{
			_swingVolumeProfile.Clear();
			_profileStartBar = startBar;
			_profileLastClosedBar = startBar - 1;
			_profileSnapshot = null;
		}

		var hasNewBars = lastClosedBar > _profileLastClosedBar;
		for (var index = _profileLastClosedBar + 1; index <= lastClosedBar; index++)
		{
			var candle = GetCandle(index);
			if (candle is null)
			{
				_swingVolumeProfile.MarkMissingPriceLevels();
				continue;
			}

			var hasPriceLevels = false;
			foreach (var level in candle.GetAllPriceLevels() ?? Enumerable.Empty<PriceVolumeInfo>())
			{
				if (level is null || level.Volume <= 0)
					continue;

				_swingVolumeProfile.Add(level.Price, level.Volume);
				hasPriceLevels = true;
			}

			if (candle.Volume > 0 && !hasPriceLevels)
				_swingVolumeProfile.MarkMissingPriceLevels();
		}

		_profileLastClosedBar = lastClosedBar;
		var range = new ProfileRange(_trailing.Bottom, _trailing.Top);
		if (hasNewBars || _profileSnapshot is null || _profileSnapshot.Range != range)
			_profileSnapshot = _swingVolumeProfile.Build(range, InstrumentInfo?.TickSize ?? 0m, ProfileRowLimit);

		return _profileSnapshot;
	}

	private void PublishRenderSnapshot(int bar)
	{
		var snapshot = new RenderSnapshot
		{
			StructureEvents = ShowInternalStructure || ShowSwingStructure ? _structureEvents.ToArray() : Array.Empty<StructureEvent>(),
			SwingLabels = ShowSwingPoints ? _swingLabels.ToArray() : Array.Empty<SwingLabelEvent>(),
			InternalOrderBlocks = ShowInternalOrderBlocks ? CloneOrderBlocks(_internalOrderBlocks) : Array.Empty<OrderBlockZone>(),
			SwingOrderBlocks = ShowSwingOrderBlocks ? CloneOrderBlocks(_swingOrderBlocks) : Array.Empty<OrderBlockZone>(),
			FairValueGaps = ShowFairValueGaps ? CloneFvgs(_fairValueGaps) : Array.Empty<FvgZone>(),
			EqualLevels = ShowEqualHighsLows ? _equalLevels.ToArray() : Array.Empty<EqualLevel>(),
			MtfLevels = _mtfLevels.ToArray(),
			PremiumDiscountZones = ShowSwingZones ? _premiumDiscountZones.ToArray() : Array.Empty<PremiumDiscountZone>(),
			VolumeProfile = UpdateSwingVolumeProfile(bar),
			TrailingTop = _trailing.Top,
			TrailingBottom = _trailing.Bottom,
			HasTrailingTop = _trailing.HasTop,
			HasTrailingBottom = _trailing.HasBottom,
			LastTopBar = _trailing.LastTopBar,
			LastBottomBar = _trailing.LastBottomBar,
			SwingTrendBias = _swingTrendBias,
			LastSignal = _lastSignal,
			CurrentPriceZone = _currentPriceZone
		};

		Volatile.Write(ref _renderSnapshot, snapshot);
	}

	private void TryPublishRenderSnapshot(int bar)
	{
		var now = Environment.TickCount64;
		var newBar = bar != _lastPublishedBar;

		if (!newBar && now < _nextRenderRefreshTick)
			return;

		PublishRenderSnapshot(bar);
		_lastPublishedBar = bar;
		_nextRenderRefreshTick = now + RenderRefreshIntervalMilliseconds;
		RedrawChart();
	}

	private static OrderBlockZone[] CloneOrderBlocks(List<OrderBlockZone> source)
	{
		if (source.Count == 0)
			return Array.Empty<OrderBlockZone>();

		var result = new OrderBlockZone[source.Count];

		for (var i = 0; i < source.Count; i++)
			result[i] = CloneOrderBlock(source[i]);

		return result;
	}

	private static FvgZone[] CloneFvgs(List<FvgZone> source)
	{
		if (source.Count == 0)
			return Array.Empty<FvgZone>();

		var result = new FvgZone[source.Count];

		for (var i = 0; i < source.Count; i++)
			result[i] = CloneFvg(source[i]);

		return result;
	}

	private static OrderBlockZone CloneOrderBlock(OrderBlockZone source)
	{
		return new OrderBlockZone
		{
			BarHigh = source.BarHigh,
			BarLow = source.BarLow,
			StartBar = source.StartBar,
			CreatedBar = source.CreatedBar,
			Bias = source.Bias,
			Scope = source.Scope,
			Mitigated = source.Mitigated,
			MitigatedBar = source.MitigatedBar
		};
	}

	private static FvgZone CloneFvg(FvgZone source)
	{
		return new FvgZone
		{
			Top = source.Top,
			Bottom = source.Bottom,
			StartBar = source.StartBar,
			EndBar = source.EndBar,
			CreatedBar = source.CreatedBar,
			Bias = source.Bias,
			Mitigated = source.Mitigated,
			MitigatedBar = source.MitigatedBar
		};
	}

	private void ResetState()
	{
		Volatile.Write(ref _renderSnapshot, RenderSnapshot.Empty);
		_swingVolumeProfile.Clear();
		_profileSnapshot = null;
		_profileStartBar = -1;
		_profileLastClosedBar = -1;
		_lastPublishedBar = -1;
		_nextRenderRefreshTick = 0;
		_opens.Clear();
		_highs.Clear();
		_lows.Clear();
		_closes.Clear();
		_times.Clear();
		_parsedHighs.Clear();
		_parsedLows.Clear();
		_trueRanges.Clear();
		_atrValues.Clear();
		_cumulativeTrueRanges.Clear();
		_structureEvents.Clear();
		_swingLabels.Clear();
		_internalOrderBlocks.Clear();
		_swingOrderBlocks.Clear();
		_fairValueGaps.Clear();
		_equalLevels.Clear();
		_mtfLevels.Clear();
		_premiumDiscountZones.Clear();
		_createdStructureKeys.Clear();
		_createdOrderBlockKeys.Clear();
		_createdFvgKeys.Clear();
		_createdEqualKeys.Clear();
		_completedFvgBars.Clear();

		ResetPivot(_swingHigh);
		ResetPivot(_swingLow);
		ResetPivot(_internalHigh);
		ResetPivot(_internalLow);
		ResetPivot(_equalHigh);
		ResetPivot(_equalLow);

		_swingDetector.Leg = BearishLeg;
		_internalDetector.Leg = BearishLeg;
		_equalDetector.Leg = BearishLeg;
		_swingTrendBias = 0;
		_internalTrendBias = 0;
		_trailing.Top = 0m;
		_trailing.Bottom = 0m;
		_trailing.HasTop = false;
		_trailing.HasBottom = false;
		_trailing.BarIndex = -1;
		_trailing.LastTopBar = -1;
		_trailing.LastBottomBar = -1;
		_hasCurrentFvgBar = false;
		_currentFvgBucket = default;
		_currentFvgBar = null;
		_fvgDeltaCum = 0m;
		_lastSignal = "无";
		_currentPriceZone = "未确认";
		_dailyTracker.Reset();
		_weeklyTracker.Reset();
		_monthlyTracker.Reset();
	}

	private void UpdateSeriesCache(int bar, decimal open, decimal high, decimal low, decimal close, DateTime time)
	{
		SetListValue(_opens, bar, open);
		SetListValue(_highs, bar, high);
		SetListValue(_lows, bar, low);
		SetListValue(_closes, bar, close);
		SetListValue(_times, bar, time);

		var trueRange = CalculateTrueRange(bar, high, low, close);
		SetListValue(_trueRanges, bar, trueRange);

		var cumulative = (bar > 0 && _cumulativeTrueRanges.Count > bar - 1 ? _cumulativeTrueRanges[bar - 1] : 0m) + trueRange;
		SetListValue(_cumulativeTrueRanges, bar, cumulative);
		SetListValue(_atrValues, bar, CalculateAtr(bar, trueRange));

		var volatility = OrderBlockFilter == OrderBlockFilterMode.Atr
			? GetAtr(bar)
			: bar > 0 ? cumulative / bar : null;
		var highVolatilityBar = volatility.HasValue && high - low >= 2m * volatility.Value;

		SetListValue(_parsedHighs, bar, highVolatilityBar ? low : high);
		SetListValue(_parsedLows, bar, highVolatilityBar ? high : low);
	}

	private decimal CalculateTrueRange(int bar, decimal high, decimal low, decimal close)
	{
		if (bar <= 0 || _closes.Count <= bar - 1)
			return high - low;

		var previousClose = _closes[bar - 1];
		return Math.Max(high - low, Math.Max(Math.Abs(high - previousClose), Math.Abs(low - previousClose)));
	}

	private decimal? CalculateAtr(int bar, decimal trueRange)
	{
		if (ATRPeriod <= 1)
			return trueRange;

		if (bar < ATRPeriod - 1)
			return null;

		if (bar == ATRPeriod - 1)
		{
			var sum = 0m;

			for (var i = 0; i <= bar; i++)
				sum += _trueRanges[i];

			return sum / ATRPeriod;
		}

		var previous = _atrValues.Count > bar - 1 ? _atrValues[bar - 1] : null;

		if (!previous.HasValue)
			return null;

		return (previous.Value * (ATRPeriod - 1) + trueRange) / ATRPeriod;
	}

	private decimal? GetAtr(int bar)
	{
		return bar >= 0 && bar < _atrValues.Count ? _atrValues[bar] : null;
	}

	private void UpdateTrendCandleColor(int bar)
	{
		if (!ShowTrendCandles)
		{
			_paintBars[bar] = null;
			return;
		}

		var color = _internalTrendBias == (int)Bias.Bullish ? ResolveSwingBullColor() : ResolveSwingBearColor();
		_paintBars[bar] = color.Convert();
	}

	private LegResult CalculateLeg(int bar, int size, StructureDetectorState detector)
	{
		if (bar < size || size <= 0)
			return new LegResult(detector.Leg, 0, false, false, false);

		var candidateBar = bar - size;
		var newLegHigh = _highs[candidateBar] > Highest(candidateBar + 1, bar);
		var newLegLow = _lows[candidateBar] < Lowest(candidateBar + 1, bar);
		var oldLeg = detector.Leg;
		var currentLeg = oldLeg;

		if (newLegHigh)
			currentLeg = BearishLeg;
		else if (newLegLow)
			currentLeg = BullishLeg;

		detector.Leg = currentLeg;

		var change = currentLeg - oldLeg;
		var newPivot = change != 0;
		var pivotHigh = change == -1;
		var pivotLow = change == 1;

		return new LegResult(currentLeg, change, newPivot, pivotHigh, pivotLow);
	}

	private decimal Highest(int from, int to)
	{
		from = Clamp(from, 0, _highs.Count - 1);
		to = Clamp(to, from, _highs.Count - 1);
		var result = _highs[from];

		for (var i = from + 1; i <= to; i++)
			result = Math.Max(result, _highs[i]);

		return result;
	}

	private decimal Lowest(int from, int to)
	{
		from = Clamp(from, 0, _lows.Count - 1);
		to = Clamp(to, from, _lows.Count - 1);
		var result = _lows[from];

		for (var i = from + 1; i <= to; i++)
			result = Math.Min(result, _lows[i]);

		return result;
	}

	private void UpdatePivot(SwingPoint pivot, decimal level, int bar)
	{
		pivot.LastLevel = pivot.CurrentLevel;
		pivot.HasLast = pivot.HasCurrent;
		pivot.CurrentLevel = level;
		pivot.HasCurrent = true;
		pivot.Crossed = false;
		pivot.BarIndex = bar;
		pivot.BarTime = bar >= 0 && bar < _times.Count ? _times[bar] : default;
	}

	private void UpdateTrailingExtremes(int bar)
	{
		if (bar < 0 || bar >= _highs.Count)
			return;

		if (_trailing.HasTop && _highs[bar] > _trailing.Top)
		{
			_trailing.Top = _highs[bar];
			_trailing.LastTopBar = bar;
		}

		if (_trailing.HasBottom && _lows[bar] < _trailing.Bottom)
		{
			_trailing.Bottom = _lows[bar];
			_trailing.LastBottomBar = bar;
		}
	}

	private bool CrossesAbove(int bar, decimal level)
	{
		if (bar <= 0)
			return false;

		var current = StructureConfirmation == StructureConfirmationMode.Close ? _closes[bar] : _highs[bar];
		var previous = StructureConfirmation == StructureConfirmationMode.Close ? _closes[bar - 1] : _highs[bar - 1];
		var crossed = current > level && previous <= level;

		if (!crossed || MinBreakAtrMultiplier <= 0m)
			return crossed;

		var atr = GetAtr(bar);
		return atr.HasValue && current - level >= atr.Value * MinBreakAtrMultiplier;
	}

	private bool CrossesBelow(int bar, decimal level)
	{
		if (bar <= 0)
			return false;

		var current = StructureConfirmation == StructureConfirmationMode.Close ? _closes[bar] : _lows[bar];
		var previous = StructureConfirmation == StructureConfirmationMode.Close ? _closes[bar - 1] : _lows[bar - 1];
		var crossed = current < level && previous >= level;

		if (!crossed || MinBreakAtrMultiplier <= 0m)
			return crossed;

		var atr = GetAtr(bar);
		return atr.HasValue && level - current >= atr.Value * MinBreakAtrMultiplier;
	}

	private bool ShouldDisplayStructure(bool internalStructure, Bias direction, StructureTag tag)
	{
		if (tag == StructureTag.Bos && !ShowBOS || tag == StructureTag.Choch && !ShowCHOCH)
			return false;

		if (internalStructure)
		{
			if (!ShowInternalStructure)
				return false;

			var filter = direction == Bias.Bullish ? InternalBullishStructure : InternalBearishStructure;
			return MatchesFilter(filter, tag);
		}

		if (!ShowSwingStructure)
			return false;

		var swingFilter = direction == Bias.Bullish ? SwingBullishStructure : SwingBearishStructure;
		return MatchesFilter(swingFilter, tag);
	}

	private static bool MatchesFilter(StructureTagFilter filter, StructureTag tag)
	{
		return filter == StructureTagFilter.All
			|| filter == StructureTagFilter.BOS && tag == StructureTag.Bos
			|| filter == StructureTagFilter.CHOCH && tag == StructureTag.Choch;
	}

	private void AddStructureEvent(SwingPoint pivot, int endBar, Bias direction, StructureTag tag, StructureScope scope)
	{
		var key = $"STRUCT:{scope}:{direction}:{tag}:{pivot.BarIndex}:{endBar}:{pivot.CurrentLevel.ToString(CultureInfo.InvariantCulture)}";

		if (!_createdStructureKeys.Add(key))
			return;

		if (Mode == DisplayMode.Present)
			_structureEvents.Clear();

		_structureEvents.Insert(0, new StructureEvent
		{
			StartBar = pivot.BarIndex,
			EndBar = endBar,
			Price = pivot.CurrentLevel,
			Direction = direction,
			Tag = tag,
			Scope = scope,
			Color = ResolveStructureColor(scope, direction)
		});

		while (_structureEvents.Count > MaxStructureEvents)
			_structureEvents.RemoveAt(_structureEvents.Count - 1);
	}

	private void AddSwingLabel(int bar, decimal price, string text, bool above, Color color)
	{
		var key = $"SWING:{bar}:{text}:{price.ToString(CultureInfo.InvariantCulture)}";

		if (!_createdStructureKeys.Add(key))
			return;

		if (Mode == DisplayMode.Present)
			_swingLabels.Clear();

		_swingLabels.Insert(0, new SwingLabelEvent
		{
			Bar = bar,
			Price = price,
			Text = text,
			Above = above,
			Color = color
		});

		while (_swingLabels.Count > MaxRenderedObjectsHardLimit)
			_swingLabels.RemoveAt(_swingLabels.Count - 1);
	}

	private void TrimOrderBlocks(List<OrderBlockZone> blocks)
	{
		var max = Math.Min(MaxSourceObjectCache, Math.Max(1, MaxOrderBlockCount));

		while (blocks.Count > max)
			blocks.RemoveAt(blocks.Count - 1);
	}

	private void StartCurrentFvgBar(DateTime bucket, int bar, decimal open, decimal high, decimal low, decimal close)
	{
		_currentFvgBucket = bucket;
		_currentFvgBar = new AggregatedBar
		{
			Bucket = bucket,
			StartBar = bar,
			EndBar = bar,
			Open = open,
			High = high,
			Low = low,
			Close = close
		};
		_hasCurrentFvgBar = true;
	}

	private void UpdateCurrentFvgBar(int bar, decimal high, decimal low, decimal close)
	{
		if (!_hasCurrentFvgBar || _currentFvgBar is null)
			return;

		_currentFvgBar.EndBar = bar;
		_currentFvgBar.High = Math.Max(_currentFvgBar.High, high);
		_currentFvgBar.Low = Math.Min(_currentFvgBar.Low, low);
		_currentFvgBar.Close = close;
	}

	private DateTime GetTimeframeBucket(DateTime time, string timeframe)
	{
		if (string.IsNullOrWhiteSpace(timeframe))
			return time;

		var text = timeframe.Trim().ToUpperInvariant();

		if (text == "D" || text == "1D")
			return time.Date;

		if (text == "W" || text == "1W")
			return StartOfWeek(time);

		if (text == "M" || text == "1M")
			return new DateTime(time.Year, time.Month, 1);

		if (text.EndsWith("D", StringComparison.Ordinal) && int.TryParse(text[..^1], out var days) && days > 0)
		{
			var epochDays = (time.Date - DateTime.MinValue.Date).Days;
			var bucketDays = epochDays / days * days;
			return DateTime.MinValue.Date.AddDays(bucketDays);
		}

		if (text.EndsWith("H", StringComparison.Ordinal) && int.TryParse(text[..^1], out var hours) && hours > 0)
			return new DateTime(time.Year, time.Month, time.Day, time.Hour / hours * hours, 0, 0);

		if (int.TryParse(text, out var minutes) && minutes > 0)
		{
			var totalMinutes = (int)time.TimeOfDay.TotalMinutes;
			var bucketMinutes = totalMinutes / minutes * minutes;
			return time.Date.AddMinutes(bucketMinutes);
		}

		return time;
	}

	private static DateTime StartOfWeek(DateTime time)
	{
		var diff = ((int)time.DayOfWeek + 6) % 7;
		return time.Date.AddDays(-diff);
	}

	private void UpdateMtfLevels(int bar)
	{
		if (bar < 0 || bar >= _times.Count)
			return;

		_mtfLevels.Clear();

		UpdateMtfTracker(_dailyTracker, bar, _times[bar].Date);
		UpdateMtfTracker(_weeklyTracker, bar, StartOfWeek(_times[bar]));
		UpdateMtfTracker(_monthlyTracker, bar, new DateTime(_times[bar].Year, _times[bar].Month, 1));

		if (ShowDailyLevels)
			AddMtfLevels(_dailyTracker, DailyLevelsStyle, DailyLevelsColor);

		if (ShowWeeklyLevels)
			AddMtfLevels(_weeklyTracker, WeeklyLevelsStyle, WeeklyLevelsColor);

		if (ShowMonthlyLevels)
			AddMtfLevels(_monthlyTracker, MonthlyLevelsStyle, MonthlyLevelsColor);
	}

	private void UpdateMtfTracker(MtfTracker tracker, int bar, DateTime bucket)
	{
		if (!tracker.HasCurrent)
		{
			StartMtfTracker(tracker, bar, bucket);
			return;
		}

		if (tracker.CurrentBucket != bucket)
		{
			tracker.PreviousHigh = tracker.CurrentHigh;
			tracker.PreviousLow = tracker.CurrentLow;
			tracker.PreviousHighBar = tracker.CurrentHighBar;
			tracker.PreviousLowBar = tracker.CurrentLowBar;
			tracker.HasPrevious = true;
			StartMtfTracker(tracker, bar, bucket);
			return;
		}

		if (_highs[bar] > tracker.CurrentHigh)
		{
			tracker.CurrentHigh = _highs[bar];
			tracker.CurrentHighBar = bar;
		}

		if (_lows[bar] < tracker.CurrentLow)
		{
			tracker.CurrentLow = _lows[bar];
			tracker.CurrentLowBar = bar;
		}
	}

	private void StartMtfTracker(MtfTracker tracker, int bar, DateTime bucket)
	{
		tracker.HasCurrent = true;
		tracker.CurrentBucket = bucket;
		tracker.CurrentHigh = _highs[bar];
		tracker.CurrentLow = _lows[bar];
		tracker.CurrentHighBar = bar;
		tracker.CurrentLowBar = bar;
	}

	private void AddMtfLevels(MtfTracker tracker, VisualLineStyle style, Color color)
	{
		if (!tracker.HasPrevious)
			return;

		_mtfLevels.Add(new MtfLevel
		{
			Label = tracker.HighLabel,
			Price = tracker.PreviousHigh,
			StartBar = tracker.PreviousHighBar,
			IsHigh = true,
			Style = style,
			Color = color
		});

		_mtfLevels.Add(new MtfLevel
		{
			Label = tracker.LowLabel,
			Price = tracker.PreviousLow,
			StartBar = tracker.PreviousLowBar,
			IsHigh = false,
			Style = style,
			Color = color
		});
	}

	private void UpdateDashboardPriceZone(int bar)
	{
		if (bar < 0 || bar >= _closes.Count || !_trailing.HasTop || !_trailing.HasBottom || _trailing.Top <= _trailing.Bottom)
		{
			_currentPriceZone = "未确认";
			return;
		}

		var close = _closes[bar];
		var top = _trailing.Top;
		var bottom = _trailing.Bottom;
		var premiumBottom = 0.95m * top + 0.05m * bottom;
		var discountTop = 0.95m * bottom + 0.05m * top;
		var equilibriumTop = 0.525m * top + 0.475m * bottom;
		var equilibriumBottom = 0.525m * bottom + 0.475m * top;

		if (close >= premiumBottom)
			_currentPriceZone = "Premium 高估区";
		else if (close <= discountTop)
			_currentPriceZone = "Discount 折价区";
		else if (close <= equilibriumTop && close >= equilibriumBottom)
			_currentPriceZone = "Equilibrium 均衡区";
		else
			_currentPriceZone = "区间中部";
	}

	private List<DashboardLine> BuildDashboardLines(RenderSnapshot snapshot)
	{
		var structureKind = snapshot.SwingTrendBias switch
		{
			(int)Bias.Bullish => DashboardLineKind.Bullish,
			(int)Bias.Bearish => DashboardLineKind.Bearish,
			_ => DashboardLineKind.Warning
		};
		var structureText = snapshot.SwingTrendBias switch
		{
			(int)Bias.Bullish => "看涨",
			(int)Bias.Bearish => "看跌",
			_ => "震荡"
		};
		var activeObCount = snapshot.InternalOrderBlocks.Count(x => !x.Mitigated) + snapshot.SwingOrderBlocks.Count(x => !x.Mitigated);
		var activeFvgCount = snapshot.FairValueGaps.Count(x => !x.Mitigated);
		var advice = ResolveChasingAdvice(snapshot);

		return new List<DashboardLine>
		{
			new($"当前结构: {structureText}", structureKind),
			new($"最近信号: {snapshot.LastSignal}", ResolveSignalKind(snapshot.LastSignal)),
			new($"所在区域: {snapshot.CurrentPriceZone}", DashboardLineKind.Default),
			new($"追单建议: {advice}", advice == "谨慎追单" ? DashboardLineKind.Warning : DashboardLineKind.Default),
			new($"OB数量: {activeObCount}", DashboardLineKind.Default),
			new($"FVG数量: {activeFvgCount}", DashboardLineKind.Default)
		};
	}

	private string ResolveChasingAdvice(RenderSnapshot snapshot)
	{
		var hasFreshObOrFvg = snapshot.InternalOrderBlocks.Any(x => !x.Mitigated) || snapshot.SwingOrderBlocks.Any(x => !x.Mitigated) || snapshot.FairValueGaps.Any(x => !x.Mitigated);

		if (snapshot.SwingTrendBias == (int)Bias.Bullish && snapshot.CurrentPriceZone.StartsWith("Premium", StringComparison.Ordinal)
			|| snapshot.SwingTrendBias == (int)Bias.Bearish && snapshot.CurrentPriceZone.StartsWith("Discount", StringComparison.Ordinal))
			return "谨慎追单";

		if (hasFreshObOrFvg)
			return "等回踩";

		return "观察";
	}

	private static DashboardLineKind ResolveSignalKind(string signal)
	{
		if (signal.Contains("看涨", StringComparison.Ordinal))
			return DashboardLineKind.Bullish;

		if (signal.Contains("看跌", StringComparison.Ordinal))
			return DashboardLineKind.Bearish;

		return DashboardLineKind.Default;
	}

	private int ResolveOrderBlockEndBar(OrderBlockZone block, int visibleLast)
	{
		if (block.Mitigated && OrderBlockMitigationAction == MitigationAction.StopExtend)
			return Math.Max(block.StartBar + 1, block.MitigatedBar);

		return Math.Max(block.StartBar + 1, Math.Max(visibleLast, CurrentBar - 1));
	}

	private int ResolveFvgEndBar(FvgZone gap, int visibleLast)
	{
		if (gap.Mitigated && FairValueGapMitigationAction == MitigationAction.StopExtend)
			return Math.Max(gap.StartBar + 1, gap.MitigatedBar);

		return Math.Max(gap.StartBar + 1, Math.Max(visibleLast, CurrentBar - 1));
	}

	private void DrawRightExtendedLevel(RenderContext context, decimal price, int startBar, int endBar, string text, Color color, bool above, VisualLineStyle style = VisualLineStyle.Dotted)
	{
		if (price <= 0)
			return;

		var x1 = GetXByBarProjected(Math.Max(0, startBar));
		var x2 = GetXByBarProjected(Math.Max(startBar + 1, endBar));
		var y = ChartInfo.GetYByPrice(price, false);
		var pen = GetPen(color, Math.Max(1, LineWidth));

		DrawStyledLine(context, pen, x1, y, x2, y, style);

		var font = GetFont(LabelSizeOption.Tiny);
		var display = $"{text} {PriceToString(price)}";
		var size = context.MeasureString(display, font);
		var rect = new Rectangle(
			Math.Max(2, x2 - (int)size.Width - 10),
			above ? y - 16 : y + 3,
			(int)size.Width + 8,
			Math.Max(14, (int)size.Height + 2));

		context.DrawString(display, font, color, rect);
	}

	private void DrawSmallPriceLabel(RenderContext context, string text, int bar, decimal price, bool above, Color color, Dictionary<int, int> lanes, RenderFont font)
	{
		var x = GetXByBarProjected(bar);
		var y = ChartInfo.GetYByPrice(price, false);
		var lane = lanes.TryGetValue(bar, out var currentLane) ? currentLane : 0;
		lanes[bar] = lane + 1;

		var size = context.MeasureString(text, font);
		var width = Math.Max(18, (int)size.Width + 6);
		var height = Math.Max(14, (int)size.Height + 2);
		var rectY = above ? y - 18 - lane * (height + 3) : y + 5 + lane * (height + 3);
		var rect = new Rectangle(x - width / 2, rectY, width, height);

		context.DrawString(text, font, color, rect, _centerFormat);
	}

	private void DrawCenteredZoneText(RenderContext context, string text, Rectangle rect, RenderFont font, Color color)
	{
		if (rect.Width < 34 || rect.Height < 12)
			return;

		var size = context.MeasureString(text, font);
		var labelRect = new Rectangle(
			rect.Left + Math.Max(2, (rect.Width - (int)size.Width) / 2),
			rect.Top + Math.Max(2, (rect.Height - (int)size.Height) / 2),
			Math.Min(rect.Width - 4, (int)size.Width + 8),
			Math.Max(14, (int)size.Height + 2));

		context.DrawString(text, font, color, labelRect, _centerFormat);
	}

	private void DrawStyledLine(RenderContext context, RenderPen pen, int x1, int y1, int x2, int y2, VisualLineStyle style)
	{
		if (style == VisualLineStyle.Solid)
		{
			context.DrawLine(pen, x1, y1, x2, y2);
			return;
		}

		var startX = (double)x1;
		var startY = (double)y1;
		var endX = (double)x2;
		var endY = (double)y2;
		var chartWidth = ChartInfo?.PriceChartContainer?.Region.Width ?? 0;

		if (chartWidth > 0 && !ClipLineToXRange(ref startX, ref startY, ref endX, ref endY, -8, chartWidth + 8))
			return;

		var dx = endX - startX;
		var dy = endY - startY;
		var length = Math.Sqrt(dx * dx + dy * dy);

		if (length <= 1)
		{
			context.DrawLine(pen, (int)Math.Round(startX), (int)Math.Round(startY), (int)Math.Round(endX), (int)Math.Round(endY));
			return;
		}

		var dash = style == VisualLineStyle.Dotted ? 2.0 : 9.0;
		var gap = style == VisualLineStyle.Dotted ? 5.0 : 6.0;
		var step = dash + gap;
		var segmentCount = (int)Math.Ceiling(length / step);

		if (segmentCount > MaxStyledLineSegments)
		{
			var scale = (double)segmentCount / MaxStyledLineSegments;
			dash *= scale;
			gap *= scale;
			step = dash + gap;
		}

		for (var distance = 0.0; distance < length; distance += step)
		{
			var segmentEnd = Math.Min(distance + dash, length);
			var sx = startX + dx * distance / length;
			var sy = startY + dy * distance / length;
			var ex = startX + dx * segmentEnd / length;
			var ey = startY + dy * segmentEnd / length;
			context.DrawLine(pen, (int)Math.Round(sx), (int)Math.Round(sy), (int)Math.Round(ex), (int)Math.Round(ey));
		}
	}

	private static bool ClipLineToXRange(ref double x1, ref double y1, ref double x2, ref double y2, double minX, double maxX)
	{
		var dx = x2 - x1;

		if (Math.Abs(dx) < double.Epsilon)
			return x1 >= minX && x1 <= maxX;

		var enter = (minX - x1) / dx;
		var exit = (maxX - x1) / dx;

		if (enter > exit)
			(enter, exit) = (exit, enter);

		var start = Math.Max(0d, enter);
		var end = Math.Min(1d, exit);

		if (start > end)
			return false;

		var originalX = x1;
		var originalY = y1;
		var dy = y2 - y1;
		x1 = originalX + dx * start;
		y1 = originalY + dy * start;
		x2 = originalX + dx * end;
		y2 = originalY + dy * end;
		return true;
	}

	private (int First, int Last) VisibleRange()
	{
		var first = Math.Max(0, FirstVisibleBarNumber);
		var last = LastVisibleBarNumber > 0 ? LastVisibleBarNumber : CurrentBar - 1;
		last = Clamp(last, first, Math.Max(first, CurrentBar - 1));
		return (first, last);
	}

	private int GetXByBarProjected(int bar)
	{
		if (ChartInfo is null || CurrentBar <= 0)
			return 0;

		if (bar <= CurrentBar - 1)
			return ChartInfo.GetXByBar(Math.Max(0, bar));

		var last = CurrentBar - 1;
		var lastX = ChartInfo.GetXByBar(last);
		return lastX + (bar - last) * EstimateBarStep(last);
	}

	private int EstimateBarStep(int bar)
	{
		if (ChartInfo is null || CurrentBar <= 1)
			return 8;

		var safeBar = Clamp(bar, 0, CurrentBar - 1);
		var currentX = ChartInfo.GetXByBar(safeBar);
		var previousX = ChartInfo.GetXByBar(Math.Max(0, safeBar - 1));
		var step = Math.Abs(currentX - previousX);

		if (step < 2 && safeBar + 1 < CurrentBar)
			step = Math.Abs(ChartInfo.GetXByBar(safeBar + 1) - currentX);

		return Math.Max(6, step);
	}

	private Rectangle NormalizeRectangle(int x1, int y1, int x2, int y2)
	{
		var left = Math.Min(x1, x2);
		var right = Math.Max(x1, x2);
		var top = Math.Min(y1, y2);
		var bottom = Math.Max(y1, y2);

		return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
	}

	private RenderFont GetDashboardFont()
	{
		return GetCachedFont(FontStyle.Regular, DashboardFontSize);
	}

	private RenderFont GetFont(LabelSizeOption size)
	{
		var points = size switch
		{
			LabelSizeOption.Tiny => Math.Max(7, DashboardFontSize - 3),
			LabelSizeOption.Small => Math.Max(8, DashboardFontSize - 1),
			_ => Math.Max(9, DashboardFontSize + 1)
		};

		return GetCachedFont(FontStyle.Bold, points);
	}

	private RenderFont GetCachedFont(FontStyle style, int points)
	{
		var key = new FontCacheKey(FontFamily, points, style);

		if (_fontCache.Count > 64)
			_fontCache.Clear();

		return _fontCache.GetOrAdd(key, static item => new RenderFont(item.Family, item.Points, item.Style, GraphicsUnit.Point, 204));
	}

	private RenderPen GetPen(Color color, int width)
	{
		var key = new PenCacheKey(color.ToArgb(), Math.Max(1, width));
		return _penCache.GetOrAdd(key, static item => new RenderPen(Color.FromArgb(item.Argb), item.Width));
	}

	private Color ResolveStructureColor(StructureScope scope, Bias direction)
	{
		if (Style == StyleMode.Monochrome)
			return direction == Bias.Bullish ? MonoBullish : MonoBearish;

		return scope == StructureScope.Internal
			? direction == Bias.Bullish ? InternalBullColor : InternalBearColor
			: direction == Bias.Bullish ? SwingBullColor : SwingBearColor;
	}

	private Color ResolveSwingBullColor()
	{
		return Style == StyleMode.Monochrome ? MonoBullish : SwingBullColor;
	}

	private Color ResolveSwingBearColor()
	{
		return Style == StyleMode.Monochrome ? MonoBearish : SwingBearColor;
	}

	private Color ResolvePremiumColor()
	{
		return Style == StyleMode.Monochrome ? MonoBearish : PremiumZoneColor;
	}

	private Color ResolveDiscountColor()
	{
		return Style == StyleMode.Monochrome ? MonoBullish : DiscountZoneColor;
	}

	private Color ResolveOrderBlockColor(OrderBlockZone block)
	{
		if (Style == StyleMode.Monochrome)
			return block.Bias == Bias.Bearish ? MonoBearish : MonoBullish;

		if (block.Scope == StructureScope.Internal)
			return block.Bias == Bias.Bearish ? InternalBearishOrderBlockColor : InternalBullishOrderBlockColor;

		return block.Bias == Bias.Bearish ? BearishOrderBlockColor : BullishOrderBlockColor;
	}

	private Color ResolveFvgColor(FvgZone gap)
	{
		if (Style == StyleMode.Monochrome)
			return gap.Bias == Bias.Bullish ? MonoBullish : MonoBearish;

		return gap.Bias == Bias.Bullish ? FairValueGapBullishColor : FairValueGapBearishColor;
	}

	private void ApplyColorTheme(ColorThemeOption theme)
	{
		if (theme == ColorThemeOption.Custom)
			return;

		if (theme == ColorThemeOption.Monochrome)
		{
			_style = StyleMode.Monochrome;
			return;
		}

		_style = StyleMode.Colored;

		if (theme == ColorThemeOption.Cyberpunk)
		{
			_internalBullColor = Color.FromArgb(255, 57, 255, 20);
			_internalBearColor = Color.FromArgb(255, 255, 49, 82);
			_swingBullColor = Color.FromArgb(255, 57, 255, 20);
			_swingBearColor = Color.FromArgb(255, 255, 49, 82);
			_internalBullishOrderBlockColor = Color.FromArgb(255, 34, 161, 255);
			_internalBearishOrderBlockColor = Color.FromArgb(255, 255, 99, 132);
			_swingBullishOrderBlockColor = Color.FromArgb(255, 45, 111, 255);
			_swingBearishOrderBlockColor = Color.FromArgb(255, 255, 38, 64);
			_fairValueGapBullishColor = Color.FromArgb(255, 0, 229, 255);
			_fairValueGapBearishColor = Color.FromArgb(255, 255, 110, 64);
			_premiumZoneColor = Color.FromArgb(255, 255, 49, 82);
			_equilibriumZoneColor = Color.FromArgb(255, 165, 180, 200);
			_discountZoneColor = Color.FromArgb(255, 57, 255, 20);
			return;
		}

		_internalBullColor = SourceGreen;
		_internalBearColor = SourceRed;
		_swingBullColor = SourceGreen;
		_swingBearColor = SourceRed;
		_internalBullishOrderBlockColor = Color.FromArgb(255, 49, 121, 245);
		_internalBearishOrderBlockColor = Color.FromArgb(255, 247, 124, 128);
		_swingBullishOrderBlockColor = Color.FromArgb(255, 24, 72, 204);
		_swingBearishOrderBlockColor = Color.FromArgb(255, 178, 40, 51);
		_fairValueGapBullishColor = Color.FromArgb(255, 0, 255, 104);
		_fairValueGapBearishColor = Color.FromArgb(255, 255, 0, 8);
		_premiumZoneColor = SourceRed;
		_equilibriumZoneColor = SourceGray;
		_discountZoneColor = SourceGreen;
	}

	private static string StructureEventText(Bias direction, StructureTag tag)
	{
		var side = direction == Bias.Bullish ? "看涨" : "看跌";
		var name = tag == StructureTag.Bos ? "BOS" : "CHOCH";
		return $"{side} {name}";
	}

	private Color WithOpacity(Color color, int opacity)
	{
		var alpha = Clamp(opacity, 0, 100) * 255 / 100;
		return Color.FromArgb(alpha, color.R, color.G, color.B);
	}

	private string PriceToString(decimal value)
	{
		if (!string.IsNullOrWhiteSpace(ChartInfo?.StringFormat))
			return string.Format(CultureInfo.InvariantCulture, ChartInfo.StringFormat, value);

		return value.ToString("0.#####", CultureInfo.InvariantCulture);
	}

	private static void ResetPivot(SwingPoint pivot)
	{
		pivot.CurrentLevel = 0m;
		pivot.LastLevel = 0m;
		pivot.HasCurrent = false;
		pivot.HasLast = false;
		pivot.Crossed = false;
		pivot.BarIndex = -1;
		pivot.BarTime = default;
	}

	private static void SetListValue<T>(List<T> list, int index, T value)
	{
		while (list.Count <= index)
			list.Add(default);

		list[index] = value;
	}

	private void SetAndRecalculate<T>(ref T field, T value)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
			return;

		field = value;
		RecalculateValues();
	}

	private void SetAndRedraw<T>(ref T field, T value)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
			return;

		field = value;
		RedrawChart();
	}

	private static int Clamp(int value, int min, int max)
	{
		return Math.Max(min, Math.Min(max, value));
	}

	private static decimal Clamp(decimal value, decimal min, decimal max)
	{
		return Math.Max(min, Math.Min(max, value));
	}

	private readonly struct LegResult
	{
		public LegResult(int leg, int change, bool newPivot, bool pivotHigh, bool pivotLow)
		{
			Leg = leg;
			Change = change;
			NewPivot = newPivot;
			PivotHigh = pivotHigh;
			PivotLow = pivotLow;
		}

		public int Leg { get; }
		public int Change { get; }
		public bool NewPivot { get; }
		public bool PivotHigh { get; }
		public bool PivotLow { get; }
	}

	private readonly struct DashboardLine
	{
		public DashboardLine(string text, DashboardLineKind kind = DashboardLineKind.Default)
		{
			Text = text;
			Kind = kind;
		}

		public string Text { get; }
		public DashboardLineKind Kind { get; }
	}

	private enum DashboardLineKind
	{
		Default,
		Bullish,
		Bearish,
		Warning
	}

	private sealed class CompletedFvgBars
	{
		private readonly List<AggregatedBar> _items = new();

		public int Count => _items.Count;

		public AggregatedBar this[Index index] => _items[index];

		public void Clear()
		{
			_items.Clear();
		}

		public bool TryAdd(AggregatedBar bar)
		{
			if (bar is null)
				return false;

			if (_items.Count > 0 && _items[^1].Bucket == bar.Bucket)
				return false;

			_items.Add(bar);

			if (_items.Count > 300)
				_items.RemoveAt(0);

			return true;
		}
	}

	#endregion

	#region 参数枚举

	public enum ParameterViewLevel
	{
		[Display(Name = "简洁 / Simple")]
		Simple,

		[Display(Name = "标准 / Standard")]
		Standard,

		[Display(Name = "专家 / Expert")]
		Expert
	}

	public enum ColorThemeOption
	{
		[Display(Name = "默认 / Default")]
		Default,

		[Display(Name = "赛博朋克 / Cyberpunk")]
		Cyberpunk,

		[Display(Name = "单色 / Monochrome")]
		Monochrome,

		[Display(Name = "自定义 / Custom")]
		Custom
	}

	public enum DisplayMode
	{
		[Display(Name = "历史模式 / Historical")]
		Historical,

		[Display(Name = "当前模式 / Present")]
		Present
	}

	public enum StyleMode
	{
		[Display(Name = "彩色 / Colored")]
		Colored,

		[Display(Name = "单色 / Monochrome")]
		Monochrome
	}

	public enum StructureTagFilter
	{
		[Display(Name = "全部 / All")]
		All,

		[Display(Name = "只显示BOS / BOS")]
		BOS,

		[Display(Name = "只显示CHOCH / CHOCH")]
		CHOCH
	}

	public enum LabelSizeOption
	{
		[Display(Name = "极小 / Tiny")]
		Tiny,

		[Display(Name = "小 / Small")]
		Small,

		[Display(Name = "正常 / Normal")]
		Normal
	}

	public enum StructureConfirmationMode
	{
		[Display(Name = "收盘价 / Close")]
		Close,

		[Display(Name = "影线 / Wick")]
		Wick
	}

	public enum OrderBlockFilterMode
	{
		[Display(Name = "ATR过滤 / ATR")]
		Atr,

		[Display(Name = "累计平均波幅 / Cumulative Mean Range")]
		CumulativeMeanRange
	}

	public enum MitigationMethod
	{
		[Display(Name = "收盘价 / Close")]
		Close,

		[Display(Name = "最高最低价 / High/Low")]
		Wick
	}

	public enum MitigationAction
	{
		[Display(Name = "删除 / Delete")]
		Delete,

		[Display(Name = "停止延伸 / StopExtend")]
		StopExtend,

		[Display(Name = "变灰 / Gray")]
		Gray
	}

	public enum VolumeProfilePlacement
	{
		[Display(Name = "贴近最新 K 线")]
		AfterLastCandle,
		[Display(Name = "靠近右侧价格轴")]
		NearPriceAxis
	}

	public enum VisualLineStyle
	{
		[Display(Name = "实线 / Solid")]
		Solid,

		[Display(Name = "虚线 / Dashed")]
		Dashed,

		[Display(Name = "点线 / Dotted")]
		Dotted
	}

	#endregion
}
