// Automatic Fibonacci retracement indicator for ATAS.
// Keep this file encoded as UTF-8 so Chinese labels render correctly.

namespace ATAS.Indicators.Technical;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Globalization;
using System.Linq;

using OFT.Attributes;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

[DisplayName("Auto Fib Retracement 自动斐波那契回撤")]
[Category("Custom")]
[Description("Automatic ZigZag based Fibonacci retracement and extension levels.")]
public class AutoFibRetracement : Indicator
{
	private const int MaxStoredPivots = 80;
	private const int MaxCrossMarkers = 120;

	private readonly List<decimal> _highs = new();
	private readonly List<decimal> _lows = new();
	private readonly List<decimal> _closes = new();
	private readonly List<decimal> _trueRanges = new();
	private readonly List<decimal?> _atrValues = new();
	private readonly List<ZigZagPivot> _pivots = new();
	private readonly List<CrossMarker> _crossMarkers = new();
	private readonly HashSet<string> _crossMarkerKeys = new();

	private readonly RenderStringFormat _leftFormat = new()
	{
		Alignment = StringAlignment.Near,
		LineAlignment = StringAlignment.Center,
		Trimming = StringTrimming.EllipsisCharacter,
		FormatFlags = StringFormatFlags.NoWrap
	};

	private readonly RenderStringFormat _rightFormat = new()
	{
		Alignment = StringAlignment.Far,
		LineAlignment = StringAlignment.Center,
		Trimming = StringTrimming.EllipsisCharacter,
		FormatFlags = StringFormatFlags.NoWrap
	};

	private readonly RenderStringFormat _centerFormat = new()
	{
		Alignment = StringAlignment.Center,
		LineAlignment = StringAlignment.Center,
		Trimming = StringTrimming.EllipsisCharacter,
		FormatFlags = StringFormatFlags.NoWrap
	};

	private FibSwing _currentSwing;
	private bool _hasCurrentSwing;
	private string _statusText = "数据不足，请降低 Depth 或加载更多历史K线";

	private decimal _deviation = 3m;
	private int _depth = 10;
	private int _atrPeriod = 10;
	private bool _reverse;
	private int _maxLookbackBars = 3000;

	private bool _extendLeft;
	private bool _extendRight = true;
	private bool _showPrices = true;
	private bool _showLevels = true;
	private FibLevelsFormat _levelsFormat = FibLevelsFormat.Values;
	private FibLabelsPosition _labelsPosition = FibLabelsPosition.Right;
	private int _backgroundTransparency = 85;
	private bool _showSwingLine = true;
	private FibVisualLineStyle _swingLineStyle = FibVisualLineStyle.Dashed;
	private Color _swingLineColor = Color.Gray;
	private FibVisualLineStyle _fibLineStyle = FibVisualLineStyle.Solid;
	private int _lineWidth = 1;
	private int _labelFontSize = 12;
	private bool _enableCrossingMarker;
	private string _fontFamily = "Microsoft YaHei";

	private bool _showLevel0 = true;
	private decimal _level0;
	private Color _colorLevel0 = Color.FromArgb(255, 120, 123, 134);
	private bool _showLevel0236 = true;
	private decimal _level0236 = 0.236m;
	private Color _colorLevel0236 = Color.FromArgb(255, 244, 67, 54);
	private bool _showLevel0382 = true;
	private decimal _level0382 = 0.382m;
	private Color _colorLevel0382 = Color.FromArgb(255, 129, 199, 132);
	private bool _showLevel05 = true;
	private decimal _level05 = 0.5m;
	private Color _colorLevel05 = Color.FromArgb(255, 76, 175, 80);
	private bool _showLevel0618 = true;
	private decimal _level0618 = 0.618m;
	private Color _colorLevel0618 = Color.FromArgb(255, 0, 150, 136);
	private bool _showLevel0786 = true;
	private decimal _level0786 = 0.786m;
	private Color _colorLevel0786 = Color.FromArgb(255, 100, 181, 246);
	private bool _showLevel1 = true;
	private decimal _level1 = 1m;
	private Color _colorLevel1 = Color.FromArgb(255, 120, 123, 134);
	private bool _showLevel1618 = true;
	private decimal _level1618 = 1.618m;
	private Color _colorLevel1618 = Color.FromArgb(255, 41, 98, 255);
	private bool _showLevel2618 = true;
	private decimal _level2618 = 2.618m;
	private Color _colorLevel2618 = Color.FromArgb(255, 244, 67, 54);
	private bool _showLevel3618 = true;
	private decimal _level3618 = 3.618m;
	private Color _colorLevel3618 = Color.FromArgb(255, 156, 39, 176);
	private bool _showLevel4236 = true;
	private decimal _level4236 = 4.236m;
	private Color _colorLevel4236 = Color.FromArgb(255, 233, 30, 99);

	private bool _showLevelNeg065;
	private decimal _levelNeg065 = -0.65m;
	private Color _colorLevelNeg065 = Color.FromArgb(255, 0, 150, 136);
	private bool _showLevelNeg0618;
	private decimal _levelNeg0618 = -0.618m;
	private Color _colorLevelNeg0618 = Color.FromArgb(255, 0, 150, 136);
	private bool _showLevelNeg0382;
	private decimal _levelNeg0382 = -0.382m;
	private Color _colorLevelNeg0382 = Color.FromArgb(255, 129, 199, 132);
	private bool _showLevelNeg0236;
	private decimal _levelNeg0236 = -0.236m;
	private Color _colorLevelNeg0236 = Color.FromArgb(255, 244, 67, 54);
	private bool _showLevel065;
	private decimal _level065 = 0.65m;
	private Color _colorLevel065 = Color.FromArgb(255, 0, 150, 136);
	private bool _showLevel1272;
	private decimal _level1272 = 1.272m;
	private Color _colorLevel1272 = Color.FromArgb(255, 129, 199, 132);
	private bool _showLevel1414;
	private decimal _level1414 = 1.414m;
	private Color _colorLevel1414 = Color.FromArgb(255, 244, 67, 54);
	private bool _showLevel165;
	private decimal _level165 = 1.65m;
	private Color _colorLevel165 = Color.FromArgb(255, 41, 98, 255);
	private bool _showLevel265;
	private decimal _level265 = 2.65m;
	private Color _colorLevel265 = Color.FromArgb(255, 244, 67, 54);
	private bool _showLevel365;
	private decimal _level365 = 3.65m;
	private Color _colorLevel365 = Color.FromArgb(255, 156, 39, 176);
	private bool _showLevel4618;
	private decimal _level4618 = 4.618m;
	private Color _colorLevel4618 = Color.FromArgb(255, 129, 199, 132);

	public AutoFibRetracement()
		: base(true)
	{
		DenyToChangePanel = true;
		DrawAbovePrice = true;
		EnableCustomDrawing = true;
		DataSeries[0].IsHidden = true;
		SubscribeToDrawingEvents(DrawingLayouts.Historical | DrawingLayouts.LatestBar | DrawingLayouts.Final);
	}

	#region 参数区域

	[Display(Name = "Deviation 偏差倍数", GroupName = "01 计算 / Calculation", Description = "价格相对前一个 Pivot 偏离多少才确认新 Pivot。数值越大，结构越大，信号越少。默认 3。", Order = 10)]
	public decimal Deviation
	{
		get => _deviation;
		set => SetAndRecalculate(ref _deviation, Clamp(value, 0.1m, 100m));
	}

	[Display(Name = "Depth 结构深度", GroupName = "01 计算 / Calculation", Description = "用于 Pivot 识别的左右确认K线数量。数值越大，结构越稳定；数值越小，结构越敏感。默认 10。", Order = 20)]
	public int Depth
	{
		get => _depth;
		set => SetAndRecalculate(ref _depth, Clamp(value, 2, 500));
	}

	[Display(Name = "ATR Period ATR周期", GroupName = "01 计算 / Calculation", Description = "用于动态偏差阈值的 ATR 周期。动态阈值 = ATR / Close * 100 * Deviation。默认 10。", Order = 30)]
	public int AtrPeriod
	{
		get => _atrPeriod;
		set => SetAndRecalculate(ref _atrPeriod, Clamp(value, 1, 500));
	}

	[Display(Name = "Reverse 反向计算", GroupName = "01 计算 / Calculation", Description = "反向计算 Fib 起点和终点。关闭时从最近 Pivot 结束价回推；开启时从最近 Swing 起点计算。默认关闭。", Order = 40)]
	public bool Reverse
	{
		get => _reverse;
		set => SetAndRecalculate(ref _reverse, value);
	}

	[Display(Name = "Max Lookback Bars 最大回看K线数量", GroupName = "01 计算 / Calculation", Description = "限制 ZigZag 扫描的历史K线数量，用于控制性能。默认 3000。", Order = 50)]
	public int MaxLookbackBars
	{
		get => _maxLookbackBars;
		set => SetAndRecalculate(ref _maxLookbackBars, Clamp(value, 200, 50000));
	}

	[Display(Name = "Extend Left 向左延伸", GroupName = "02 显示 / Display", Description = "将 Fib 水平线向左延伸到当前可见区域。默认关闭。", Order = 10)]
	public bool ExtendLeft
	{
		get => _extendLeft;
		set => SetAndRedraw(ref _extendLeft, value);
	}

	[Display(Name = "Extend Right 向右延伸", GroupName = "02 显示 / Display", Description = "将 Fib 水平线向右延伸到最新价格或当前可见区域。默认开启。", Order = 20)]
	public bool ExtendRight
	{
		get => _extendRight;
		set => SetAndRedraw(ref _extendRight, value);
	}

	[Display(Name = "Show Prices 显示价格", GroupName = "02 显示 / Display", Description = "在标签中显示对应价格。关闭后只显示级别。默认开启。", Order = 30)]
	public bool ShowPrices
	{
		get => _showPrices;
		set => SetAndRedraw(ref _showPrices, value);
	}

	[Display(Name = "Show Levels 显示级别", GroupName = "02 显示 / Display", Description = "在标签中显示 Fib 级别。关闭后只显示价格。默认开启。", Order = 40)]
	public bool ShowLevels
	{
		get => _showLevels;
		set => SetAndRedraw(ref _showLevels, value);
	}

	[Display(Name = "Levels Format 级别格式", GroupName = "02 显示 / Display", Description = "控制级别显示为数值或百分比。Values 显示 0.618；Percent 显示 61.8%。默认 Values。", Order = 50)]
	public FibLevelsFormat LevelsFormat
	{
		get => _levelsFormat;
		set => SetAndRedraw(ref _levelsFormat, value);
	}

	[Display(Name = "Labels Position 标签位置", GroupName = "02 显示 / Display", Description = "控制标签显示在左侧还是右侧。默认 Right。", Order = 60)]
	public FibLabelsPosition LabelsPosition
	{
		get => _labelsPosition;
		set => SetAndRedraw(ref _labelsPosition, value);
	}

	[Display(Name = "Background Transparency 背景透明度", GroupName = "02 显示 / Display", Description = "相邻 Fib 区间填充的透明度，0 为不透明，100 为完全透明。默认 85。", Order = 70)]
	public int BackgroundTransparency
	{
		get => _backgroundTransparency;
		set => SetAndRedraw(ref _backgroundTransparency, Clamp(value, 0, 100));
	}

	[Display(Name = "Show Swing Line 显示结构线", GroupName = "02 显示 / Display", Description = "显示最近 ZigZag Swing 起点到终点的结构线。默认开启。", Order = 80)]
	public bool ShowSwingLine
	{
		get => _showSwingLine;
		set => SetAndRedraw(ref _showSwingLine, value);
	}

	[Display(Name = "Swing Line Style 结构线样式", GroupName = "02 显示 / Display", Description = "最近 ZigZag Swing 结构线的样式。默认 Dashed。", Order = 90)]
	public FibVisualLineStyle SwingLineStyle
	{
		get => _swingLineStyle;
		set => SetAndRedraw(ref _swingLineStyle, value);
	}

	[Display(Name = "Swing Line Color 结构线颜色", GroupName = "02 显示 / Display", Description = "最近 ZigZag Swing 结构线颜色。默认 Gray。", Order = 100)]
	public Color SwingLineColor
	{
		get => _swingLineColor;
		set => SetAndRedraw(ref _swingLineColor, value);
	}

	[Display(Name = "Fib Line Style 斐波线样式", GroupName = "02 显示 / Display", Description = "Fib 水平线统一样式。默认 Solid。", Order = 110)]
	public FibVisualLineStyle FibLineStyle
	{
		get => _fibLineStyle;
		set => SetAndRedraw(ref _fibLineStyle, value);
	}

	[Display(Name = "Line Width 线宽", GroupName = "02 显示 / Display", Description = "Fib 水平线和结构线宽度。默认 1。", Order = 120)]
	public int LineWidth
	{
		get => _lineWidth;
		set => SetAndRedraw(ref _lineWidth, Clamp(value, 1, 8));
	}

	[Display(Name = "Label Font Size 标签字号", GroupName = "02 显示 / Display", Description = "Fib 标签文字大小。默认 12。", Order = 130)]
	public int LabelFontSize
	{
		get => _labelFontSize;
		set => SetAndRedraw(ref _labelFontSize, Clamp(value, 7, 30));
	}

	[Display(Name = "Enable Crossing Marker 穿越提示", GroupName = "02 显示 / Display", Description = "价格穿越 Fib Level 时在图表上做轻量标记。默认关闭。", Order = 140)]
	public bool EnableCrossingMarker
	{
		get => _enableCrossingMarker;
		set => SetAndRecalculate(ref _enableCrossingMarker, value);
	}

	[Display(Name = "Font Family 字体", GroupName = "02 显示 / Display", Description = "标签字体。中文系统建议使用 Microsoft YaHei。", Order = 150)]
	public string FontFamily
	{
		get => _fontFamily;
		set => SetAndRedraw(ref _fontFamily, string.IsNullOrWhiteSpace(value) ? "Microsoft YaHei" : value);
	}

	[Display(Name = "显示 0 / Show 0", GroupName = "03 常用级别 / Common Levels", Description = "显示 0 Fib 水平线。默认开启。", Order = 10)]
	public bool ShowLevel0 { get => _showLevel0; set => SetAndRecalculate(ref _showLevel0, value); }

	[Display(Name = "0 数值 / Level 0 Value", GroupName = "03 常用级别 / Common Levels", Description = "0 Fib 水平线数值。默认 0。", Order = 11)]
	public decimal Level0 { get => _level0; set => SetAndRecalculate(ref _level0, value); }

	[Display(Name = "0 颜色 / Level 0 Color", GroupName = "03 常用级别 / Common Levels", Description = "0 Fib 水平线颜色。", Order = 12)]
	public Color Level0Color { get => _colorLevel0; set => SetAndRedraw(ref _colorLevel0, value); }

	[Display(Name = "显示 0.236 / Show 0.236", GroupName = "03 常用级别 / Common Levels", Description = "显示 0.236 Fib 水平线。默认开启。", Order = 20)]
	public bool ShowLevel0236 { get => _showLevel0236; set => SetAndRecalculate(ref _showLevel0236, value); }

	[Display(Name = "0.236 数值 / Level 0.236 Value", GroupName = "03 常用级别 / Common Levels", Description = "0.236 Fib 水平线数值。默认 0.236。", Order = 21)]
	public decimal Level0236 { get => _level0236; set => SetAndRecalculate(ref _level0236, value); }

	[Display(Name = "0.236 颜色 / Level 0.236 Color", GroupName = "03 常用级别 / Common Levels", Description = "0.236 Fib 水平线颜色。", Order = 22)]
	public Color Level0236Color { get => _colorLevel0236; set => SetAndRedraw(ref _colorLevel0236, value); }

	[Display(Name = "显示 0.382 / Show 0.382", GroupName = "03 常用级别 / Common Levels", Description = "显示 0.382 Fib 水平线。默认开启。", Order = 30)]
	public bool ShowLevel0382 { get => _showLevel0382; set => SetAndRecalculate(ref _showLevel0382, value); }

	[Display(Name = "0.382 数值 / Level 0.382 Value", GroupName = "03 常用级别 / Common Levels", Description = "0.382 Fib 水平线数值。默认 0.382。", Order = 31)]
	public decimal Level0382 { get => _level0382; set => SetAndRecalculate(ref _level0382, value); }

	[Display(Name = "0.382 颜色 / Level 0.382 Color", GroupName = "03 常用级别 / Common Levels", Description = "0.382 Fib 水平线颜色。", Order = 32)]
	public Color Level0382Color { get => _colorLevel0382; set => SetAndRedraw(ref _colorLevel0382, value); }

	[Display(Name = "显示 0.5 / Show 0.5", GroupName = "03 常用级别 / Common Levels", Description = "显示 0.5 Fib 水平线。默认开启。", Order = 40)]
	public bool ShowLevel05 { get => _showLevel05; set => SetAndRecalculate(ref _showLevel05, value); }

	[Display(Name = "0.5 数值 / Level 0.5 Value", GroupName = "03 常用级别 / Common Levels", Description = "0.5 Fib 水平线数值。默认 0.5。", Order = 41)]
	public decimal Level05 { get => _level05; set => SetAndRecalculate(ref _level05, value); }

	[Display(Name = "0.5 颜色 / Level 0.5 Color", GroupName = "03 常用级别 / Common Levels", Description = "0.5 Fib 水平线颜色。", Order = 42)]
	public Color Level05Color { get => _colorLevel05; set => SetAndRedraw(ref _colorLevel05, value); }

	[Display(Name = "显示 0.618 / Show 0.618", GroupName = "03 常用级别 / Common Levels", Description = "显示 0.618 Fib 水平线。默认开启。", Order = 50)]
	public bool ShowLevel0618 { get => _showLevel0618; set => SetAndRecalculate(ref _showLevel0618, value); }

	[Display(Name = "0.618 数值 / Level 0.618 Value", GroupName = "03 常用级别 / Common Levels", Description = "0.618 Fib 水平线数值。默认 0.618。", Order = 51)]
	public decimal Level0618 { get => _level0618; set => SetAndRecalculate(ref _level0618, value); }

	[Display(Name = "0.618 颜色 / Level 0.618 Color", GroupName = "03 常用级别 / Common Levels", Description = "0.618 Fib 水平线颜色。", Order = 52)]
	public Color Level0618Color { get => _colorLevel0618; set => SetAndRedraw(ref _colorLevel0618, value); }

	[Display(Name = "显示 0.786 / Show 0.786", GroupName = "03 常用级别 / Common Levels", Description = "显示 0.786 Fib 水平线。默认开启。", Order = 60)]
	public bool ShowLevel0786 { get => _showLevel0786; set => SetAndRecalculate(ref _showLevel0786, value); }

	[Display(Name = "0.786 数值 / Level 0.786 Value", GroupName = "03 常用级别 / Common Levels", Description = "0.786 Fib 水平线数值。默认 0.786。", Order = 61)]
	public decimal Level0786 { get => _level0786; set => SetAndRecalculate(ref _level0786, value); }

	[Display(Name = "0.786 颜色 / Level 0.786 Color", GroupName = "03 常用级别 / Common Levels", Description = "0.786 Fib 水平线颜色。", Order = 62)]
	public Color Level0786Color { get => _colorLevel0786; set => SetAndRedraw(ref _colorLevel0786, value); }

	[Display(Name = "显示 1 / Show 1", GroupName = "03 常用级别 / Common Levels", Description = "显示 1 Fib 水平线。默认开启。", Order = 70)]
	public bool ShowLevel1 { get => _showLevel1; set => SetAndRecalculate(ref _showLevel1, value); }

	[Display(Name = "1 数值 / Level 1 Value", GroupName = "03 常用级别 / Common Levels", Description = "1 Fib 水平线数值。默认 1。", Order = 71)]
	public decimal Level1 { get => _level1; set => SetAndRecalculate(ref _level1, value); }

	[Display(Name = "1 颜色 / Level 1 Color", GroupName = "03 常用级别 / Common Levels", Description = "1 Fib 水平线颜色。", Order = 72)]
	public Color Level1Color { get => _colorLevel1; set => SetAndRedraw(ref _colorLevel1, value); }

	[Display(Name = "显示 1.618 / Show 1.618", GroupName = "03 常用级别 / Common Levels", Description = "显示 1.618 Fib 水平线。默认开启。", Order = 80)]
	public bool ShowLevel1618 { get => _showLevel1618; set => SetAndRecalculate(ref _showLevel1618, value); }

	[Display(Name = "1.618 数值 / Level 1.618 Value", GroupName = "03 常用级别 / Common Levels", Description = "1.618 Fib 水平线数值。默认 1.618。", Order = 81)]
	public decimal Level1618 { get => _level1618; set => SetAndRecalculate(ref _level1618, value); }

	[Display(Name = "1.618 颜色 / Level 1.618 Color", GroupName = "03 常用级别 / Common Levels", Description = "1.618 Fib 水平线颜色。", Order = 82)]
	public Color Level1618Color { get => _colorLevel1618; set => SetAndRedraw(ref _colorLevel1618, value); }

	[Display(Name = "显示 2.618 / Show 2.618", GroupName = "03 常用级别 / Common Levels", Description = "显示 2.618 Fib 水平线。默认开启。", Order = 90)]
	public bool ShowLevel2618 { get => _showLevel2618; set => SetAndRecalculate(ref _showLevel2618, value); }

	[Display(Name = "2.618 数值 / Level 2.618 Value", GroupName = "03 常用级别 / Common Levels", Description = "2.618 Fib 水平线数值。默认 2.618。", Order = 91)]
	public decimal Level2618 { get => _level2618; set => SetAndRecalculate(ref _level2618, value); }

	[Display(Name = "2.618 颜色 / Level 2.618 Color", GroupName = "03 常用级别 / Common Levels", Description = "2.618 Fib 水平线颜色。", Order = 92)]
	public Color Level2618Color { get => _colorLevel2618; set => SetAndRedraw(ref _colorLevel2618, value); }

	[Display(Name = "显示 3.618 / Show 3.618", GroupName = "03 常用级别 / Common Levels", Description = "显示 3.618 Fib 水平线。默认开启。", Order = 100)]
	public bool ShowLevel3618 { get => _showLevel3618; set => SetAndRecalculate(ref _showLevel3618, value); }

	[Display(Name = "3.618 数值 / Level 3.618 Value", GroupName = "03 常用级别 / Common Levels", Description = "3.618 Fib 水平线数值。默认 3.618。", Order = 101)]
	public decimal Level3618 { get => _level3618; set => SetAndRecalculate(ref _level3618, value); }

	[Display(Name = "3.618 颜色 / Level 3.618 Color", GroupName = "03 常用级别 / Common Levels", Description = "3.618 Fib 水平线颜色。", Order = 102)]
	public Color Level3618Color { get => _colorLevel3618; set => SetAndRedraw(ref _colorLevel3618, value); }

	[Display(Name = "显示 4.236 / Show 4.236", GroupName = "03 常用级别 / Common Levels", Description = "显示 4.236 Fib 水平线。默认开启。", Order = 110)]
	public bool ShowLevel4236 { get => _showLevel4236; set => SetAndRecalculate(ref _showLevel4236, value); }

	[Display(Name = "4.236 数值 / Level 4.236 Value", GroupName = "03 常用级别 / Common Levels", Description = "4.236 Fib 水平线数值。默认 4.236。", Order = 111)]
	public decimal Level4236 { get => _level4236; set => SetAndRecalculate(ref _level4236, value); }

	[Display(Name = "4.236 颜色 / Level 4.236 Color", GroupName = "03 常用级别 / Common Levels", Description = "4.236 Fib 水平线颜色。", Order = 112)]
	public Color Level4236Color { get => _colorLevel4236; set => SetAndRedraw(ref _colorLevel4236, value); }

	[Display(Name = "显示 -0.65 / Show -0.65", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 -0.65 Fib 水平线。默认关闭。", Order = 10)]
	public bool ShowLevelNeg065 { get => _showLevelNeg065; set => SetAndRecalculate(ref _showLevelNeg065, value); }

	[Display(Name = "-0.65 数值 / Level -0.65 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "-0.65 Fib 水平线数值。", Order = 11)]
	public decimal LevelNeg065 { get => _levelNeg065; set => SetAndRecalculate(ref _levelNeg065, value); }

	[Display(Name = "-0.65 颜色 / Level -0.65 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "-0.65 Fib 水平线颜色。", Order = 12)]
	public Color LevelNeg065Color { get => _colorLevelNeg065; set => SetAndRedraw(ref _colorLevelNeg065, value); }

	[Display(Name = "显示 -0.618 / Show -0.618", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 -0.618 Fib 水平线。默认关闭。", Order = 20)]
	public bool ShowLevelNeg0618 { get => _showLevelNeg0618; set => SetAndRecalculate(ref _showLevelNeg0618, value); }

	[Display(Name = "-0.618 数值 / Level -0.618 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "-0.618 Fib 水平线数值。", Order = 21)]
	public decimal LevelNeg0618 { get => _levelNeg0618; set => SetAndRecalculate(ref _levelNeg0618, value); }

	[Display(Name = "-0.618 颜色 / Level -0.618 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "-0.618 Fib 水平线颜色。", Order = 22)]
	public Color LevelNeg0618Color { get => _colorLevelNeg0618; set => SetAndRedraw(ref _colorLevelNeg0618, value); }

	[Display(Name = "显示 -0.382 / Show -0.382", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 -0.382 Fib 水平线。默认关闭。", Order = 30)]
	public bool ShowLevelNeg0382 { get => _showLevelNeg0382; set => SetAndRecalculate(ref _showLevelNeg0382, value); }

	[Display(Name = "-0.382 数值 / Level -0.382 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "-0.382 Fib 水平线数值。", Order = 31)]
	public decimal LevelNeg0382 { get => _levelNeg0382; set => SetAndRecalculate(ref _levelNeg0382, value); }

	[Display(Name = "-0.382 颜色 / Level -0.382 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "-0.382 Fib 水平线颜色。", Order = 32)]
	public Color LevelNeg0382Color { get => _colorLevelNeg0382; set => SetAndRedraw(ref _colorLevelNeg0382, value); }

	[Display(Name = "显示 -0.236 / Show -0.236", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 -0.236 Fib 水平线。默认关闭。", Order = 40)]
	public bool ShowLevelNeg0236 { get => _showLevelNeg0236; set => SetAndRecalculate(ref _showLevelNeg0236, value); }

	[Display(Name = "-0.236 数值 / Level -0.236 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "-0.236 Fib 水平线数值。", Order = 41)]
	public decimal LevelNeg0236 { get => _levelNeg0236; set => SetAndRecalculate(ref _levelNeg0236, value); }

	[Display(Name = "-0.236 颜色 / Level -0.236 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "-0.236 Fib 水平线颜色。", Order = 42)]
	public Color LevelNeg0236Color { get => _colorLevelNeg0236; set => SetAndRedraw(ref _colorLevelNeg0236, value); }

	[Display(Name = "显示 0.65 / Show 0.65", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 0.65 Fib 水平线。默认关闭。", Order = 50)]
	public bool ShowLevel065 { get => _showLevel065; set => SetAndRecalculate(ref _showLevel065, value); }

	[Display(Name = "0.65 数值 / Level 0.65 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "0.65 Fib 水平线数值。", Order = 51)]
	public decimal Level065 { get => _level065; set => SetAndRecalculate(ref _level065, value); }

	[Display(Name = "0.65 颜色 / Level 0.65 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "0.65 Fib 水平线颜色。", Order = 52)]
	public Color Level065Color { get => _colorLevel065; set => SetAndRedraw(ref _colorLevel065, value); }

	[Display(Name = "显示 1.272 / Show 1.272", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 1.272 Fib 水平线。默认关闭。", Order = 60)]
	public bool ShowLevel1272 { get => _showLevel1272; set => SetAndRecalculate(ref _showLevel1272, value); }

	[Display(Name = "1.272 数值 / Level 1.272 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "1.272 Fib 水平线数值。", Order = 61)]
	public decimal Level1272 { get => _level1272; set => SetAndRecalculate(ref _level1272, value); }

	[Display(Name = "1.272 颜色 / Level 1.272 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "1.272 Fib 水平线颜色。", Order = 62)]
	public Color Level1272Color { get => _colorLevel1272; set => SetAndRedraw(ref _colorLevel1272, value); }

	[Display(Name = "显示 1.414 / Show 1.414", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 1.414 Fib 水平线。默认关闭。", Order = 70)]
	public bool ShowLevel1414 { get => _showLevel1414; set => SetAndRecalculate(ref _showLevel1414, value); }

	[Display(Name = "1.414 数值 / Level 1.414 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "1.414 Fib 水平线数值。", Order = 71)]
	public decimal Level1414 { get => _level1414; set => SetAndRecalculate(ref _level1414, value); }

	[Display(Name = "1.414 颜色 / Level 1.414 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "1.414 Fib 水平线颜色。", Order = 72)]
	public Color Level1414Color { get => _colorLevel1414; set => SetAndRedraw(ref _colorLevel1414, value); }

	[Display(Name = "显示 1.65 / Show 1.65", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 1.65 Fib 水平线。默认关闭。", Order = 80)]
	public bool ShowLevel165 { get => _showLevel165; set => SetAndRecalculate(ref _showLevel165, value); }

	[Display(Name = "1.65 数值 / Level 1.65 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "1.65 Fib 水平线数值。", Order = 81)]
	public decimal Level165 { get => _level165; set => SetAndRecalculate(ref _level165, value); }

	[Display(Name = "1.65 颜色 / Level 1.65 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "1.65 Fib 水平线颜色。", Order = 82)]
	public Color Level165Color { get => _colorLevel165; set => SetAndRedraw(ref _colorLevel165, value); }

	[Display(Name = "显示 2.65 / Show 2.65", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 2.65 Fib 水平线。默认关闭。", Order = 90)]
	public bool ShowLevel265 { get => _showLevel265; set => SetAndRecalculate(ref _showLevel265, value); }

	[Display(Name = "2.65 数值 / Level 2.65 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "2.65 Fib 水平线数值。", Order = 91)]
	public decimal Level265 { get => _level265; set => SetAndRecalculate(ref _level265, value); }

	[Display(Name = "2.65 颜色 / Level 2.65 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "2.65 Fib 水平线颜色。", Order = 92)]
	public Color Level265Color { get => _colorLevel265; set => SetAndRedraw(ref _colorLevel265, value); }

	[Display(Name = "显示 3.65 / Show 3.65", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 3.65 Fib 水平线。默认关闭。", Order = 100)]
	public bool ShowLevel365 { get => _showLevel365; set => SetAndRecalculate(ref _showLevel365, value); }

	[Display(Name = "3.65 数值 / Level 3.65 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "3.65 Fib 水平线数值。", Order = 101)]
	public decimal Level365 { get => _level365; set => SetAndRecalculate(ref _level365, value); }

	[Display(Name = "3.65 颜色 / Level 3.65 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "3.65 Fib 水平线颜色。", Order = 102)]
	public Color Level365Color { get => _colorLevel365; set => SetAndRedraw(ref _colorLevel365, value); }

	[Display(Name = "显示 4.618 / Show 4.618", GroupName = "04 扩展级别 / Extra Levels", Description = "显示 4.618 Fib 水平线。默认关闭。", Order = 110)]
	public bool ShowLevel4618 { get => _showLevel4618; set => SetAndRecalculate(ref _showLevel4618, value); }

	[Display(Name = "4.618 数值 / Level 4.618 Value", GroupName = "04 扩展级别 / Extra Levels", Description = "4.618 Fib 水平线数值。", Order = 111)]
	public decimal Level4618 { get => _level4618; set => SetAndRecalculate(ref _level4618, value); }

	[Display(Name = "4.618 颜色 / Level 4.618 Color", GroupName = "04 扩展级别 / Extra Levels", Description = "4.618 Fib 水平线颜色。", Order = 112)]
	public Color Level4618Color { get => _colorLevel4618; set => SetAndRedraw(ref _colorLevel4618, value); }

	#endregion

	protected override void OnCalculate(int bar, decimal value)
	{
		if (bar == 0)
			ResetState();

		var candle = GetCandle(bar);

		if (candle is null)
			return;

		UpdateSeriesCache(bar, candle.High, candle.Low, candle.Close);

		var lookbackStart = Math.Max(0, CurrentBar - MaxLookbackBars);
		var pivotBar = bar - Depth;

		if (pivotBar >= lookbackStart + Depth && bar >= Depth * 2)
			ConfirmPivot(pivotBar, bar);

		UpdateCurrentSwing();

		if (EnableCrossingMarker)
			UpdateCrossingMarkers(bar);
	}

	protected override void OnRender(RenderContext context, DrawingLayouts layout)
	{
		if (ChartInfo?.PriceChartContainer is null || CurrentBar <= 0)
			return;

		if (!_hasCurrentSwing)
		{
			DrawStatus(context);
			return;
		}

		var levels = GetEnabledLevelConfigs()
			.Select(level => new FibRenderLevel(level, GetFibPrice(level.Value)))
			.OrderBy(level => level.Value)
			.ToList();

		if (levels.Count == 0)
			return;

		var (first, last) = VisibleRange();
		var range = ResolveLineBars(first, last);

		DrawBackgroundBands(context, levels, range.StartBar, range.EndBar);

		if (ShowSwingLine)
			DrawSwingLine(context);

		foreach (var level in levels)
			DrawFibLevel(context, level, range.StartBar, range.EndBar, first, last);

		if (EnableCrossingMarker)
			DrawCrossMarkers(context, first, last);
	}

	private void ResetState()
	{
		_highs.Clear();
		_lows.Clear();
		_closes.Clear();
		_trueRanges.Clear();
		_atrValues.Clear();
		_pivots.Clear();
		_crossMarkers.Clear();
		_crossMarkerKeys.Clear();
		_currentSwing = default;
		_hasCurrentSwing = false;
		_statusText = "数据不足，请降低 Depth 或加载更多历史K线";
	}

	private void UpdateSeriesCache(int bar, decimal high, decimal low, decimal close)
	{
		SetListValue(_highs, bar, high);
		SetListValue(_lows, bar, low);
		SetListValue(_closes, bar, close);

		var previousClose = bar > 0 && bar - 1 < _closes.Count ? _closes[bar - 1] : close;
		var trueRange = Math.Max(high - low, Math.Max(Math.Abs(high - previousClose), Math.Abs(low - previousClose)));
		SetListValue(_trueRanges, bar, trueRange);
		SetListValue(_atrValues, bar, CalculateAtr(bar));
	}

	private decimal? CalculateAtr(int bar)
	{
		if (AtrPeriod <= 1)
			return _trueRanges[bar];

		if (bar < AtrPeriod - 1)
			return null;

		if (bar == AtrPeriod - 1)
		{
			var sum = 0m;

			for (var i = 0; i < AtrPeriod; i++)
				sum += _trueRanges[i];

			return sum / AtrPeriod;
		}

		var previous = _atrValues[bar - 1];

		if (previous is null)
			return null;

		return (previous.Value * (AtrPeriod - 1) + _trueRanges[bar]) / AtrPeriod;
	}

	private void ConfirmPivot(int pivotBar, int confirmationBar)
	{
		if (!HasBar(pivotBar) || !HasBar(confirmationBar))
			return;

		var isHigh = IsPivotHigh(pivotBar, Depth);
		var isLow = IsPivotLow(pivotBar, Depth);

		if (!isHigh && !isLow)
			return;

		if (isHigh && isLow)
		{
			ProcessDualPivot(pivotBar, confirmationBar);
			return;
		}

		if (isHigh)
			ProcessPotentialPivot(new ZigZagPivot(pivotBar, _highs[pivotBar], true), confirmationBar);
		else
			ProcessPotentialPivot(new ZigZagPivot(pivotBar, _lows[pivotBar], false), confirmationBar);
	}

	private void ProcessDualPivot(int pivotBar, int confirmationBar)
	{
		if (_pivots.Count == 0)
		{
			ProcessPotentialPivot(new ZigZagPivot(pivotBar, _highs[pivotBar], true), confirmationBar);
			return;
		}

		var last = _pivots[^1];
		var highDistance = PercentDistance(last.Price, _highs[pivotBar]);
		var lowDistance = PercentDistance(last.Price, _lows[pivotBar]);

		if (last.IsHigh)
			ProcessPotentialPivot(new ZigZagPivot(pivotBar, _lows[pivotBar], false), confirmationBar);
		else if (last.IsLow)
			ProcessPotentialPivot(new ZigZagPivot(pivotBar, _highs[pivotBar], true), confirmationBar);
		else if (highDistance >= lowDistance)
			ProcessPotentialPivot(new ZigZagPivot(pivotBar, _highs[pivotBar], true), confirmationBar);
		else
			ProcessPotentialPivot(new ZigZagPivot(pivotBar, _lows[pivotBar], false), confirmationBar);
	}

	private void ProcessPotentialPivot(ZigZagPivot pivot, int confirmationBar)
	{
		if (_pivots.Count == 0)
		{
			AddPivot(pivot);
			return;
		}

		var last = _pivots[^1];

		if (last.IsHigh == pivot.IsHigh)
		{
			if (IsMoreExtreme(pivot, last))
				_pivots[^1] = pivot;

			return;
		}

		if (!DeviationReached(last.Price, pivot.Price, confirmationBar))
			return;

		AddPivot(pivot);
	}

	private void AddPivot(ZigZagPivot pivot)
	{
		_pivots.Add(pivot);

		while (_pivots.Count > MaxStoredPivots)
			_pivots.RemoveAt(0);
	}

	private bool IsPivotHigh(int index, int depth)
	{
		var price = _highs[index];
		var start = Math.Max(0, index - depth);
		var end = Math.Min(_highs.Count - 1, index + depth);

		for (var i = start; i <= end; i++)
		{
			if (i == index)
				continue;

			if (_highs[i] > price)
				return false;

			if (_highs[i] == price && i > index)
				return false;
		}

		return true;
	}

	private bool IsPivotLow(int index, int depth)
	{
		var price = _lows[index];
		var start = Math.Max(0, index - depth);
		var end = Math.Min(_lows.Count - 1, index + depth);

		for (var i = start; i <= end; i++)
		{
			if (i == index)
				continue;

			if (_lows[i] < price)
				return false;

			if (_lows[i] == price && i > index)
				return false;
		}

		return true;
	}

	private bool DeviationReached(decimal fromPrice, decimal toPrice, int confirmationBar)
	{
		var threshold = DeviationThreshold(confirmationBar);

		if (threshold is null)
		{
			_statusText = "数据不足，请降低 ATR Period 或加载更多历史K线";
			return false;
		}

		var distance = PercentDistance(fromPrice, toPrice);
		return distance >= threshold.Value;
	}

	private decimal? DeviationThreshold(int bar)
	{
		if (!HasBar(bar) || bar >= _atrValues.Count || _atrValues[bar] is null)
			return null;

		var close = _closes[bar];

		if (close <= 0)
			return null;

		return _atrValues[bar].Value / close * 100m * Deviation;
	}

	private void UpdateCurrentSwing()
	{
		if (_pivots.Count < 2)
		{
			_hasCurrentSwing = false;
			_statusText = "数据不足，请降低 Depth 或加载更多历史K线";
			return;
		}

		var swingStart = _pivots[^2];
		var swingEnd = _pivots[^1];
		var startPrice = Reverse ? swingStart.Price : swingEnd.Price;
		var endPrice = Reverse ? swingEnd.Price : swingStart.Price;
		var height = (startPrice > endPrice ? -1m : 1m) * Math.Abs(startPrice - endPrice);

		if (height == 0)
		{
			_hasCurrentSwing = false;
			_statusText = "最近 Swing 高低点重合，暂时无法绘制 Fib";
			return;
		}

		_currentSwing = new FibSwing(swingStart, swingEnd, startPrice, endPrice, height);
		_hasCurrentSwing = true;
	}

	private void UpdateCrossingMarkers(int bar)
	{
		if (!_hasCurrentSwing || bar <= 0 || !HasBar(bar) || !HasBar(bar - 1))
			return;

		var close = _closes[bar];
		var previousClose = _closes[bar - 1];

		foreach (var level in GetEnabledLevelConfigs())
		{
			var price = GetFibPrice(level.Value);

			if (!Crossed(close, previousClose, price))
				continue;

			var key = $"{bar}:{level.Value.ToString(CultureInfo.InvariantCulture)}:{price.ToString(CultureInfo.InvariantCulture)}";

			if (!_crossMarkerKeys.Add(key))
				continue;

			_crossMarkers.Add(new CrossMarker(bar, price, FormatLevelValue(level.Value), level.Color));

			while (_crossMarkers.Count > MaxCrossMarkers)
			{
				var removed = _crossMarkers[0];
				_crossMarkerKeys.Remove(removed.Key);
				_crossMarkers.RemoveAt(0);
			}
		}
	}

	private void DrawStatus(RenderContext context)
	{
		var region = ChartInfo.PriceChartContainer.Region;
		var font = GetFont(FontStyle.Regular, Math.Max(10, LabelFontSize));
		var width = Math.Min(360, Math.Max(220, region.Width - 24));
		var rect = new Rectangle(region.Left + 12, region.Top + 12, width, 30);

		context.FillRectangle(Color.FromArgb(105, 0, 0, 0), rect);
		context.DrawRectangle(new RenderPen(Color.FromArgb(90, 180, 180, 180), 1), rect);
		context.DrawString(_statusText, font, Color.FromArgb(255, 230, 230, 230), rect, _centerFormat);
	}

	private void DrawSwingLine(RenderContext context)
	{
		var start = _currentSwing.SwingStart;
		var end = _currentSwing.SwingEnd;
		var x1 = GetXByBarProjected(start.Bar);
		var x2 = GetXByBarProjected(end.Bar);
		var y1 = ChartInfo.GetYByPrice(start.Price, false);
		var y2 = ChartInfo.GetYByPrice(end.Price, false);
		var pen = new RenderPen(WithOpacity(SwingLineColor, 82), LineWidth);

		DrawStyledLine(context, pen, x1, y1, x2, y2, SwingLineStyle);
	}

	private void DrawBackgroundBands(RenderContext context, List<FibRenderLevel> levels, int startBar, int endBar)
	{
		if (BackgroundTransparency >= 100 || levels.Count < 2)
			return;

		var x1 = GetXByBarProjected(startBar);
		var x2 = GetXByBarProjected(Math.Max(startBar + 1, endBar));

		for (var i = 1; i < levels.Count; i++)
		{
			var previous = levels[i - 1];
			var current = levels[i];
			var y1 = ChartInfo.GetYByPrice(previous.Price, false);
			var y2 = ChartInfo.GetYByPrice(current.Price, false);
			var rect = NormalizeRectangle(x1, y1, x2, y2);

			if (rect.Width <= 1 || rect.Height <= 1)
				continue;

			context.FillRectangle(WithTransparency(current.Color, BackgroundTransparency), rect);
		}
	}

	private void DrawFibLevel(RenderContext context, FibRenderLevel level, int startBar, int endBar, int firstVisible, int lastVisible)
	{
		var x1 = GetXByBarProjected(startBar);
		var x2 = GetXByBarProjected(Math.Max(startBar + 1, endBar));
		var y = ChartInfo.GetYByPrice(level.Price, false);
		var pen = new RenderPen(level.Color, level.LineWidth);

		DrawStyledLine(context, pen, x1, y, x2, y, level.LineStyle);

		var label = BuildLabel(level.Value, level.Price);

		if (string.IsNullOrWhiteSpace(label))
			return;

		DrawLevelLabel(context, label, level.Price, level.Color, firstVisible, lastVisible);
	}

	private void DrawLevelLabel(RenderContext context, string text, decimal price, Color color, int firstVisible, int lastVisible)
	{
		var font = GetFont(FontStyle.Regular, LabelFontSize);
		var size = context.MeasureString(text, font);
		var width = Math.Max(36, (int)size.Width + 10);
		var height = Math.Max(16, (int)size.Height + 4);
		var xAnchorBar = LabelsPosition == FibLabelsPosition.Left
			? ExtendLeft ? firstVisible : _currentSwing.SwingStart.Bar
			: ExtendRight ? Math.Max(lastVisible, CurrentBar - 1) : _currentSwing.SwingEnd.Bar;
		var xAnchor = GetXByBarProjected(xAnchorBar);
		var x = LabelsPosition == FibLabelsPosition.Left ? xAnchor - width - 6 : xAnchor + 6;
		var y = ChartInfo.GetYByPrice(price, false) - height / 2;
		var region = ChartInfo.PriceChartContainer.Region;

		x = Clamp(x, region.Left + 2, Math.Max(region.Left + 2, region.Right - width - 2));
		y = Clamp(y, region.Top + 2, Math.Max(region.Top + 2, region.Bottom - height - 2));

		var rect = new Rectangle(x, y, width, height);
		context.FillRectangle(Color.FromArgb(60, 0, 0, 0), rect);
		context.DrawString(text, font, color, rect, LabelsPosition == FibLabelsPosition.Left ? _rightFormat : _leftFormat);
	}

	private void DrawCrossMarkers(RenderContext context, int firstVisible, int lastVisible)
	{
		foreach (var marker in _crossMarkers)
		{
			if (marker.Bar < firstVisible || marker.Bar > lastVisible)
				continue;

			var x = GetXByBarProjected(marker.Bar);
			var y = ChartInfo.GetYByPrice(marker.Price, false);
			var outer = new Rectangle(x - 4, y - 4, 8, 8);
			var inner = new Rectangle(x - 2, y - 2, 4, 4);

			context.FillEllipse(WithOpacity(marker.Color, 50), outer);
			context.FillEllipse(marker.Color, inner);
		}
	}

	private (int StartBar, int EndBar) ResolveLineBars(int firstVisible, int lastVisible)
	{
		var startBar = ExtendLeft ? firstVisible : _currentSwing.SwingStart.Bar;
		var endBar = ExtendRight ? Math.Max(lastVisible, CurrentBar - 1) : _currentSwing.SwingEnd.Bar;

		if (endBar <= startBar)
			endBar = startBar + 1;

		return (startBar, endBar);
	}

	private decimal GetFibPrice(decimal level)
	{
		return _currentSwing.StartPrice + _currentSwing.Height * level;
	}

	private List<FibLevelConfig> GetEnabledLevelConfigs()
	{
		return GetLevelConfigs().Where(level => level.Show).ToList();
	}

	private IEnumerable<FibLevelConfig> GetLevelConfigs()
	{
		yield return CreateLevel(ShowLevelNeg065, LevelNeg065, LevelNeg065Color);
		yield return CreateLevel(ShowLevelNeg0618, LevelNeg0618, LevelNeg0618Color);
		yield return CreateLevel(ShowLevelNeg0382, LevelNeg0382, LevelNeg0382Color);
		yield return CreateLevel(ShowLevelNeg0236, LevelNeg0236, LevelNeg0236Color);
		yield return CreateLevel(ShowLevel0, Level0, Level0Color);
		yield return CreateLevel(ShowLevel0236, Level0236, Level0236Color);
		yield return CreateLevel(ShowLevel0382, Level0382, Level0382Color);
		yield return CreateLevel(ShowLevel05, Level05, Level05Color);
		yield return CreateLevel(ShowLevel0618, Level0618, Level0618Color);
		yield return CreateLevel(ShowLevel065, Level065, Level065Color);
		yield return CreateLevel(ShowLevel0786, Level0786, Level0786Color);
		yield return CreateLevel(ShowLevel1, Level1, Level1Color);
		yield return CreateLevel(ShowLevel1272, Level1272, Level1272Color);
		yield return CreateLevel(ShowLevel1414, Level1414, Level1414Color);
		yield return CreateLevel(ShowLevel1618, Level1618, Level1618Color);
		yield return CreateLevel(ShowLevel165, Level165, Level165Color);
		yield return CreateLevel(ShowLevel2618, Level2618, Level2618Color);
		yield return CreateLevel(ShowLevel265, Level265, Level265Color);
		yield return CreateLevel(ShowLevel3618, Level3618, Level3618Color);
		yield return CreateLevel(ShowLevel365, Level365, Level365Color);
		yield return CreateLevel(ShowLevel4236, Level4236, Level4236Color);
		yield return CreateLevel(ShowLevel4618, Level4618, Level4618Color);
	}

	private FibLevelConfig CreateLevel(bool show, decimal value, Color color)
	{
		return new FibLevelConfig(show, value, color, LineWidth, FibLineStyle);
	}

	private string BuildLabel(decimal level, decimal price)
	{
		if (!ShowLevels && !ShowPrices)
			return string.Empty;

		var parts = new List<string>(2);

		if (ShowLevels)
			parts.Add(FormatLevelValue(level));

		if (ShowPrices)
			parts.Add($"({PriceToString(price)})");

		return string.Join(" ", parts);
	}

	private string FormatLevelValue(decimal level)
	{
		if (LevelsFormat == FibLevelsFormat.Percent)
			return $"{TrimDecimal(level * 100m)}%";

		return TrimDecimal(level);
	}

	private string PriceToString(decimal value)
	{
		var rounded = RoundToTick(value);

		if (!string.IsNullOrWhiteSpace(ChartInfo?.StringFormat))
			return string.Format(CultureInfo.InvariantCulture, ChartInfo.StringFormat, rounded);

		return rounded.ToString("0.#####", CultureInfo.InvariantCulture);
	}

	private decimal RoundToTick(decimal value)
	{
		var tick = InstrumentInfo?.TickSize ?? 0m;

		if (tick <= 0)
			return value;

		return Math.Round(value / tick, 0, MidpointRounding.AwayFromZero) * tick;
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

	private void DrawStyledLine(RenderContext context, RenderPen pen, int x1, int y1, int x2, int y2, FibVisualLineStyle style)
	{
		if (style == FibVisualLineStyle.Solid)
		{
			context.DrawLine(pen, x1, y1, x2, y2);
			return;
		}

		var dx = x2 - x1;
		var dy = y2 - y1;
		var length = Math.Sqrt(dx * dx + dy * dy);

		if (length <= 1)
		{
			context.DrawLine(pen, x1, y1, x2, y2);
			return;
		}

		var dash = style == FibVisualLineStyle.Dotted ? 2.0 : 9.0;
		var gap = style == FibVisualLineStyle.Dotted ? 5.0 : 6.0;
		var step = dash + gap;

		for (var distance = 0.0; distance < length; distance += step)
		{
			var segmentEnd = Math.Min(distance + dash, length);
			var sx = x1 + dx * distance / length;
			var sy = y1 + dy * distance / length;
			var ex = x1 + dx * segmentEnd / length;
			var ey = y1 + dy * segmentEnd / length;
			context.DrawLine(pen, (int)Math.Round(sx), (int)Math.Round(sy), (int)Math.Round(ex), (int)Math.Round(ey));
		}
	}

	private Rectangle NormalizeRectangle(int x1, int y1, int x2, int y2)
	{
		var left = Math.Min(x1, x2);
		var right = Math.Max(x1, x2);
		var top = Math.Min(y1, y2);
		var bottom = Math.Max(y1, y2);

		return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
	}

	private RenderFont GetFont(FontStyle style, int points)
	{
		return new RenderFont(FontFamily, Math.Max(7, points), style, GraphicsUnit.Point, 204);
	}

	private bool HasBar(int bar)
	{
		return bar >= 0 && bar < _highs.Count && bar < _lows.Count && bar < _closes.Count;
	}

	private static bool Crossed(decimal close, decimal previousClose, decimal price)
	{
		return price > close && price < previousClose || price < close && price > previousClose;
	}

	private static bool IsMoreExtreme(ZigZagPivot candidate, ZigZagPivot current)
	{
		return candidate.IsHigh ? candidate.Price > current.Price : candidate.Price < current.Price;
	}

	private static decimal PercentDistance(decimal fromPrice, decimal toPrice)
	{
		if (fromPrice == 0)
			return 0m;

		return Math.Abs(toPrice - fromPrice) / Math.Abs(fromPrice) * 100m;
	}

	private static string TrimDecimal(decimal value)
	{
		return value.ToString("0.########", CultureInfo.InvariantCulture);
	}

	private Color WithOpacity(Color color, int opacity)
	{
		var alpha = Clamp(opacity, 0, 100) * 255 / 100;
		return Color.FromArgb(alpha, color.R, color.G, color.B);
	}

	private Color WithTransparency(Color color, int transparency)
	{
		var alpha = (100 - Clamp(transparency, 0, 100)) * 255 / 100;
		return Color.FromArgb(alpha, color.R, color.G, color.B);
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

	private static void SetListValue<T>(List<T> list, int index, T value)
	{
		while (list.Count <= index)
			list.Add(default);

		list[index] = value;
	}

	private static int Clamp(int value, int min, int max)
	{
		return Math.Max(min, Math.Min(max, value));
	}

	private static decimal Clamp(decimal value, decimal min, decimal max)
	{
		return Math.Max(min, Math.Min(max, value));
	}

	private readonly struct ZigZagPivot
	{
		public ZigZagPivot(int bar, decimal price, bool isHigh)
		{
			Bar = bar;
			Price = price;
			IsHigh = isHigh;
		}

		public int Bar { get; }
		public decimal Price { get; }
		public bool IsHigh { get; }
		public bool IsLow => !IsHigh;
	}

	private readonly struct FibSwing
	{
		public FibSwing(ZigZagPivot swingStart, ZigZagPivot swingEnd, decimal startPrice, decimal endPrice, decimal height)
		{
			SwingStart = swingStart;
			SwingEnd = swingEnd;
			StartPrice = startPrice;
			EndPrice = endPrice;
			Height = height;
		}

		public ZigZagPivot SwingStart { get; }
		public ZigZagPivot SwingEnd { get; }
		public decimal StartPrice { get; }
		public decimal EndPrice { get; }
		public decimal Height { get; }
	}

	private readonly struct FibLevelConfig
	{
		public FibLevelConfig(bool show, decimal value, Color color, int lineWidth, FibVisualLineStyle lineStyle)
		{
			Show = show;
			Value = value;
			Color = color;
			LineWidth = lineWidth;
			LineStyle = lineStyle;
		}

		public bool Show { get; }
		public decimal Value { get; }
		public Color Color { get; }
		public int LineWidth { get; }
		public FibVisualLineStyle LineStyle { get; }
	}

	private readonly struct FibRenderLevel
	{
		public FibRenderLevel(FibLevelConfig config, decimal price)
		{
			Value = config.Value;
			Color = config.Color;
			LineWidth = config.LineWidth;
			LineStyle = config.LineStyle;
			Price = price;
		}

		public decimal Value { get; }
		public Color Color { get; }
		public int LineWidth { get; }
		public FibVisualLineStyle LineStyle { get; }
		public decimal Price { get; }
	}

	private readonly struct CrossMarker
	{
		public CrossMarker(int bar, decimal price, string text, Color color)
		{
			Bar = bar;
			Price = price;
			Text = text;
			Color = color;
			Key = $"{bar}:{text}:{price.ToString(CultureInfo.InvariantCulture)}";
		}

		public int Bar { get; }
		public decimal Price { get; }
		public string Text { get; }
		public Color Color { get; }
		public string Key { get; }
	}

	public enum FibLevelsFormat
	{
		[Display(Name = "Values 数值")]
		Values,

		[Display(Name = "Percent 百分比")]
		Percent
	}

	public enum FibLabelsPosition
	{
		[Display(Name = "Left 左侧")]
		Left,

		[Display(Name = "Right 右侧")]
		Right
	}

	public enum FibVisualLineStyle
	{
		[Display(Name = "Solid 实线")]
		Solid,

		[Display(Name = "Dashed 虚线")]
		Dashed,

		[Display(Name = "Dotted 点线")]
		Dotted
	}
}
