//+------------------------------------------------------------------+
//| Smart Money Concepts [LuxAlgo] - MetaTrader 5 refactor           |
//| Original work: LuxAlgo                                           |
//| License: CC BY-NC-SA 4.0                                        |
//| https://creativecommons.org/licenses/by-nc-sa/4.0/               |
//|                                                                  |
//| This file is a platform refactor of the supplied Pine v5 source. |
//| Detection formulas and execution order are intentionally kept.   |
//+------------------------------------------------------------------+
#property copyright "LuxAlgo / MT5 platform refactor"
#property link      "https://creativecommons.org/licenses/by-nc-sa/4.0/"
#property version   "1.00"
#property indicator_chart_window
#property indicator_buffers 5
#property indicator_plots   1
#property indicator_label1  "趋势K线"
#property indicator_type1   DRAW_COLOR_CANDLES
#property indicator_color1  C'8,153,129',C'242,54,69'
#property indicator_style1  STYLE_SOLID
#property indicator_width1  1

enum SMCMode
  {
   SMC_MODE_HISTORICAL = 0, // 历史模式
   SMC_MODE_PRESENT    = 1  // 当前模式
  };

enum SMCTheme
  {
   SMC_THEME_COLORED    = 0, // 彩色
   SMC_THEME_MONOCHROME = 1  // 单色
  };

enum SMCStructureFilter
  {
   SMC_STRUCTURE_ALL   = 0, // 全部
   SMC_STRUCTURE_BOS   = 1, // BOS
   SMC_STRUCTURE_CHOCH = 2  // CHoCH
  };

enum SMCTextSize
  {
   SMC_SIZE_TINY   = 7, // 极小
   SMC_SIZE_SMALL  = 9, // 小
   SMC_SIZE_NORMAL = 11 // 正常
  };

enum SMCOrderBlockFilter
  {
   SMC_OB_ATR              = 0, // ATR
   SMC_OB_CUMULATIVE_RANGE = 1  // 累计平均波幅
  };

enum SMCOrderBlockMitigation
  {
   SMC_OB_CLOSE    = 0, // 收盘价
   SMC_OB_HIGH_LOW = 1  // 最高价/最低价
  };

enum SMCLevelStyle
  {
   SMC_LEVEL_SOLID  = 0, // 实线
   SMC_LEVEL_DASHED = 1, // 虚线
   SMC_LEVEL_DOTTED = 2  // 点线
  };

enum SMCDisplayDensity
  {
   SMC_DENSITY_COMPACT  = 0, // 精简
   SMC_DENSITY_STANDARD = 1, // 标准
   SMC_DENSITY_FULL     = 2  // 完整历史
  };

input group "聪明钱"
input SMCMode  InpMode         = SMC_MODE_HISTORICAL; // 显示模式
input SMCTheme InpTheme        = SMC_THEME_COLORED;   // 配色风格
input bool     InpColorCandles = false;                // K线趋势着色
input int      InpGraphicsTransparency = 80;           // 订单块/FVG/溢价折价区透明度（0～100）
input SMCTextSize InpBlockLabelSize = SMC_SIZE_TINY;   // 订单块/FVG文字大小
input bool     InpAutoTextContrast = true;             // 根据亮暗背景自动增强文字和线条

input group "显示密度与历史清理"
input SMCDisplayDensity InpDisplayDensity      = SMC_DENSITY_STANDARD; // 显示密度
input int               InpHistoryDisplayBars = 800;                  // 历史显示范围（K线）
input int               InpSwingStructureKeep = 15;                   // 摆动结构保留数量
input int               InpInternalStructureKeep = 20;                // 内部结构保留数量
input int               InpSwingPointKeep     = 20;                   // 摆动点保留数量
input int               InpEqualHighLowKeep   = 5;                    // EQH/EQL各自保留数量
input int               InpFVGKeepEachSide    = 3;                    // 多头/空头FVG各自保留数量

input group "实时内部结构"
input bool               InpShowInternals          = true;              // 显示内部结构
input SMCStructureFilter InpInternalBullFilter     = SMC_STRUCTURE_ALL; // 多头结构类型
input color              InpInternalBullColor      = C'8,153,129';      // 内部多头颜色
input SMCStructureFilter InpInternalBearFilter     = SMC_STRUCTURE_ALL; // 空头结构类型
input color              InpInternalBearColor      = C'242,54,69';      // 内部空头颜色
input bool               InpInternalConfluence     = false;             // 启用汇合过滤
input SMCTextSize        InpInternalStructureSize = SMC_SIZE_TINY;     // 内部结构标签大小

input group "实时摆动结构"
input bool               InpShowStructure       = true;              // 显示摆动结构
input SMCStructureFilter InpSwingBullFilter      = SMC_STRUCTURE_ALL; // 多头结构类型
input color              InpSwingBullColor       = C'8,153,129';      // 摆动多头颜色
input SMCStructureFilter InpSwingBearFilter      = SMC_STRUCTURE_ALL; // 空头结构类型
input color              InpSwingBearColor       = C'242,54,69';      // 摆动空头颜色
input SMCTextSize        InpSwingStructureSize  = SMC_SIZE_SMALL;    // 摆动结构标签大小
input bool               InpShowSwingPoints      = true;              // 显示摆动点
input int                InpSwingLength          = 50;                // 摆动确认长度
input bool               InpShowStrongWeak       = true;              // 显示强弱高低点

input group "订单块"
input bool                    InpShowInternalOrderBlocks = true;  // 显示内部订单块
input int                     InpInternalOrderBlocksCount = 5;    // 内部订单块数量
input bool                    InpShowSwingOrderBlocks    = true;  // 显示摆动订单块
input int                     InpSwingOrderBlocksCount    = 5;     // 摆动订单块数量
input SMCOrderBlockFilter     InpOrderBlockFilter         = SMC_OB_ATR;      // 订单块过滤方式
input SMCOrderBlockMitigation InpOrderBlockMitigation     = SMC_OB_HIGH_LOW; // 订单块失效依据
input color                   InpInternalBullishOBColor   = C'49,121,245';   // 内部多头订单块颜色
input color                   InpInternalBearishOBColor   = C'247,124,128';  // 内部空头订单块颜色
input color                   InpSwingBullishOBColor      = C'24,72,204';    // 摆动多头订单块颜色
input color                   InpSwingBearishOBColor      = C'178,40,51';    // 摆动空头订单块颜色

input group "等高点/等低点"
input bool        InpShowEqualHighLow = true;          // 显示等高点/等低点
input int         InpEqualLength      = 3;             // 确认K线数量
input double      InpEqualThreshold   = 0.1;           // 灵敏度阈值（0～0.5）
input SMCTextSize InpEqualLabelSize   = SMC_SIZE_TINY; // 标签大小

input group "公允价值缺口"
input bool            InpShowFairValueGaps = true;           // 显示公允价值缺口
input bool            InpAutoFVGThreshold  = true;           // 自动过滤阈值
input ENUM_TIMEFRAMES InpFVGTimeframe      = PERIOD_CURRENT; // 检测周期
input color           InpBullishFVGColor   = C'0,255,104';   // 多头缺口颜色
input color           InpBearishFVGColor   = C'255,0,8';     // 空头缺口颜色
input int             InpFVGExtend         = 10;             // 向右延伸K线数

input group "多周期高低点"
input bool          InpShowDailyLevels   = true;            // 显示日线高低点
input SMCLevelStyle InpDailyStyle        = SMC_LEVEL_SOLID; // 日线样式
input color         InpDailyColor        = C'33,87,243';    // 日线颜色
input bool          InpShowWeeklyLevels  = true;            // 显示周线高低点
input SMCLevelStyle InpWeeklyStyle       = SMC_LEVEL_SOLID; // 周线样式
input color         InpWeeklyColor       = C'33,87,243';    // 周线颜色
input bool          InpShowMonthlyLevels = true;            // 显示月线高低点
input SMCLevelStyle InpMonthlyStyle      = SMC_LEVEL_SOLID; // 月线样式
input color         InpMonthlyColor      = C'33,87,243';    // 月线颜色

input group "溢价与折价区域"
input bool  InpShowPremiumDiscount = true;           // 显示溢价/折价区域
input color InpPremiumZoneColor     = C'242,54,69';  // 溢价区颜色
input color InpEquilibriumZoneColor = C'135,139,148';// 均衡区颜色
input color InpDiscountZoneColor    = C'8,153,129';  // 折价区颜色

input group "MT5 提醒"
input bool InpEnableAlerts = false; // 启用指标提醒

input group "Performance diagnostics"
input bool InpEnablePerformanceLog = true; // Log slow structure/MTF/drawing stages
input int  InpPerformanceLogThresholdMs = 100; // Minimum total calculation time to log

#define BULLISH_LEG 1
#define BEARISH_LEG 0
#define BULLISH     1
#define BEARISH    -1
#define MAX_OB_STORE 100
#define MAX_FVG_STORE 100
#define PINE_MAX_OBJECTS 500
#define MAX_CALCULATION_BARS 5000

const color GREEN        = C'8,153,129';
const color RED          = C'242,54,69';
const color BLUE         = C'33,87,243';
const color GRAY         = C'135,139,148';
const color MONO_BULLISH = C'178,181,190';
const color MONO_BEARISH = C'93,96,107';
struct AlertsState
  {
   bool internalBullishBOS;
   bool internalBearishBOS;
   bool internalBullishCHoCH;
   bool internalBearishCHoCH;
   bool swingBullishBOS;
   bool swingBearishBOS;
   bool swingBullishCHoCH;
   bool swingBearishCHoCH;
   bool internalBullishOrderBlock;
   bool internalBearishOrderBlock;
   bool swingBullishOrderBlock;
   bool swingBearishOrderBlock;
   bool equalHighs;
   bool equalLows;
   bool bullishFairValueGap;
   bool bearishFairValueGap;
  };

struct TrailingExtremes
  {
   double   top;
   double   bottom;
   datetime barTime;
   int      barIndex;
   datetime lastTopTime;
   datetime lastBottomTime;
  };

struct FairValueGap
  {
   double top;
   double bottom;
   int    bias;
   string topBox;
   string bottomBox;
   string labelName;
   string topLine;
   string middleLine;
   string bottomLine;
   datetime leftTime;
   datetime rightTime;
   double visualTop;
   double visualBottom;
   color drawColor;
  };

struct Pivot
  {
   double   currentLevel;
   double   lastLevel;
   bool     crossed;
   datetime barTime;
   int      barIndex;
  };

struct OrderBlock
  {
   double   barHigh;
   double   barLow;
   datetime barTime;
   int      bias;
  };

struct MtfLevelSnapshot
  {
   bool     valid;
   datetime currentPeriodTime;
   double   high;
   double   low;
   datetime highTime;
   datetime lowTime;
  };

MqlRates g_rates[];
double   g_atr[];
double   g_parsedHigh[];
double   g_parsedLow[];
double   g_candleOpen[];
double   g_candleHigh[];
double   g_candleLow[];
double   g_candleClose[];
double   g_candleColor[];

Pivot g_swingHigh;
Pivot g_swingLow;
Pivot g_internalHigh;
Pivot g_internalLow;
Pivot g_equalHigh;
Pivot g_equalLow;
TrailingExtremes g_trailing;
OrderBlock g_swingOrderBlocks[];
OrderBlock g_internalOrderBlocks[];
FairValueGap g_fairValueGaps[];
AlertsState g_alerts;
MtfLevelSnapshot g_mtfLevelCache[3];

int    g_swingTrend=0;
int    g_internalTrend=0;
int    g_swingLeg=0;
int    g_internalLeg=0;
int    g_equalLeg=0;
long   g_objectCounter=0;
double g_fvgCum=0.0;
string g_prefix="SMC5_A_";
bool   g_hasRendered=false;
datetime g_lastBuiltBar=0;
datetime g_lastAlertBar=0;
bool     g_allowDrawing=true;
int      g_bufferOffset=0;
int      g_sourceBars=0;
int      g_historyCapacity=0;
int      g_processedClosedBars=0;
double   g_cumulativeTR=0.0;
long     g_volatilitySamples=0;
long     g_fvgSamples=0;
datetime g_lastFvgMtfPeriod=0;
string   g_lineObjects[];
string   g_textObjects[];
string   g_boxObjects[];
string   g_swingStructureEvents[];
string   g_internalStructureEvents[];
string   g_swingPointEvents[];
string   g_equalHighEvents[];
string   g_equalLowEvents[];

bool IsValue(const double value)
  {
   return(value!=EMPTY_VALUE && MathIsValidNumber(value));
  }

int EffectiveDensityLimit(const int standardValue,const int compactMinimum=1)
  {
   // Keep the bookkeeping arrays bounded even in Full mode. MT5 chart object
   // limits make retaining more entries invisible and only wastes memory.
   if(InpDisplayDensity==SMC_DENSITY_FULL) return(PINE_MAX_OBJECTS);
   if(InpDisplayDensity==SMC_DENSITY_COMPACT)
      return(MathMax(compactMinimum,standardValue/2));
   return(MathMax(compactMinimum,standardValue));
  }

int EffectiveHistoryBars(const int totalBars)
  {
   if(InpDisplayDensity==SMC_DENSITY_FULL) return(MathMin(totalBars,MAX_CALCULATION_BARS));
   if(InpDisplayDensity==SMC_DENSITY_COMPACT)
      return(MathMin(totalBars,MathMax(100,InpHistoryDisplayBars/2)));
   return(MathMin(totalBars,MathMax(100,InpHistoryDisplayBars)));
  }

int EffectiveCalculationBars(const int totalBars)
  {
   int warmup=MathMax(250,MathMax(InpSwingLength+10,InpEqualLength+10));
   int requested=EffectiveHistoryBars(totalBars)+warmup;
   return(MathMin(totalBars,MathMin(MAX_CALCULATION_BARS,requested)));
  }

void ResetAlerts()
  {
   g_alerts.internalBullishBOS=false;
   g_alerts.internalBearishBOS=false;
   g_alerts.internalBullishCHoCH=false;
   g_alerts.internalBearishCHoCH=false;
   g_alerts.swingBullishBOS=false;
   g_alerts.swingBearishBOS=false;
   g_alerts.swingBullishCHoCH=false;
   g_alerts.swingBearishCHoCH=false;
   g_alerts.internalBullishOrderBlock=false;
   g_alerts.internalBearishOrderBlock=false;
   g_alerts.swingBullishOrderBlock=false;
   g_alerts.swingBearishOrderBlock=false;
   g_alerts.equalHighs=false;
   g_alerts.equalLows=false;
   g_alerts.bullishFairValueGap=false;
   g_alerts.bearishFairValueGap=false;
  }

void InitPivot(Pivot &pivot)
  {
   pivot.currentLevel=EMPTY_VALUE;
   pivot.lastLevel=EMPTY_VALUE;
   pivot.crossed=false;
   pivot.barTime=0;
   pivot.barIndex=0;
  }

void ResetState()
  {
   InitPivot(g_swingHigh);
   InitPivot(g_swingLow);
   InitPivot(g_internalHigh);
   InitPivot(g_internalLow);
   InitPivot(g_equalHigh);
   InitPivot(g_equalLow);
   g_swingTrend=0;
   g_internalTrend=0;
   g_swingLeg=0;
   g_internalLeg=0;
   g_equalLeg=0;
   g_trailing.top=EMPTY_VALUE;
   g_trailing.bottom=EMPTY_VALUE;
   g_trailing.barTime=0;
   g_trailing.barIndex=0;
   g_trailing.lastTopTime=0;
   g_trailing.lastBottomTime=0;
   ArrayResize(g_swingOrderBlocks,0);
   ArrayResize(g_internalOrderBlocks,0);
   ArrayResize(g_fairValueGaps,0);
   g_objectCounter=0;
   g_fvgCum=0.0;
   g_fvgSamples=0;
   g_lastFvgMtfPeriod=0;
   g_cumulativeTR=0.0;
   g_volatilitySamples=0;
   g_processedClosedBars=0;
   for(int i=0;i<3;i++)
     {
      g_mtfLevelCache[i].valid=false;
      g_mtfLevelCache[i].currentPeriodTime=0;
     }
   ResetAlerts();
  }

color ThemeBullish(const color selected)
  {
   return(InpTheme==SMC_THEME_MONOCHROME ? MONO_BULLISH : selected);
  }

color ThemeBearish(const color selected)
  {
   return(InpTheme==SMC_THEME_MONOCHROME ? MONO_BEARISH : selected);
  }

void SetTrendCandle(const int index,const double openPrice,const double highPrice,
                    const double lowPrice,const double closePrice)
  {
   int bufferIndex=g_bufferOffset+index;
   if(bufferIndex<0 || bufferIndex>=ArraySize(g_candleOpen)) return;
   if(!InpColorCandles)
     {
      g_candleOpen[bufferIndex]=EMPTY_VALUE;
      g_candleHigh[bufferIndex]=EMPTY_VALUE;
      g_candleLow[bufferIndex]=EMPTY_VALUE;
      g_candleClose[bufferIndex]=EMPTY_VALUE;
      g_candleColor[bufferIndex]=EMPTY_VALUE;
      return;
     }

   g_candleOpen[bufferIndex]=openPrice;
   g_candleHigh[bufferIndex]=highPrice;
   g_candleLow[bufferIndex]=lowPrice;
   g_candleClose[bufferIndex]=closePrice;
   g_candleColor[bufferIndex]=(g_internalTrend==BULLISH ? 0.0 : 1.0);
  }

color TransparentColor(const color base,const int transparency)
  {
   // MT5 standard chart objects ignore the ARGB alpha byte.  Blend the
   // requested color with the actual chart background instead, which gives
   // the same visible opacity control for trend lines, text and rectangles.
   int value=(int)MathMax(0,MathMin(100,transparency));
   long backgroundValue=0;
   if(!ChartGetInteger(0,CHART_COLOR_BACKGROUND,0,backgroundValue))
      backgroundValue=(long)clrBlack;

   uint foreground=(uint)base;
   uint background=(uint)((color)backgroundValue);
   int foregroundWeight=100-value;

   int red=(int)MathRound(((foreground&0xFF)*foregroundWeight+(background&0xFF)*value)/100.0);
   int green=(int)MathRound((((foreground>>8)&0xFF)*foregroundWeight+((background>>8)&0xFF)*value)/100.0);
   int blue=(int)MathRound((((foreground>>16)&0xFF)*foregroundWeight+((background>>16)&0xFF)*value)/100.0);
   return((color)(red|(green<<8)|(blue<<16)));
  }

color BlendColor(const color source,const color target,const int targetPercent)
  {
   int value=(int)MathMax(0,MathMin(100,targetPercent));
   uint foreground=(uint)source;
   uint background=(uint)target;
   int sourceWeight=100-value;
   int red=(int)MathRound(((foreground&0xFF)*sourceWeight+(background&0xFF)*value)/100.0);
   int green=(int)MathRound((((foreground>>8)&0xFF)*sourceWeight+((background>>8)&0xFF)*value)/100.0);
   int blue=(int)MathRound((((foreground>>16)&0xFF)*sourceWeight+((background>>16)&0xFF)*value)/100.0);
   return((color)(red|(green<<8)|(blue<<16)));
  }

int ColorLuminance(const color value)
  {
   uint rgb=(uint)value;
   int red=(int)(rgb&0xFF);
   int green=(int)((rgb>>8)&0xFF);
   int blue=(int)((rgb>>16)&0xFF);
   return((299*red+587*green+114*blue)/1000);
  }

color ReadableObjectColor(const color base)
  {
   if(!InpAutoTextContrast) return(base);
   long backgroundValue=0;
   if(!ChartGetInteger(0,CHART_COLOR_BACKGROUND,0,backgroundValue)) return(base);
   color background=(color)backgroundValue;
   int backgroundLight=ColorLuminance(background);
   int baseLight=ColorLuminance(base);
   if(backgroundLight>180 && baseLight>95) return(BlendColor(base,clrBlack,28));
   if(backgroundLight<75 && baseLight<130) return(BlendColor(base,clrWhite,28));
   return(base);
  }

string UniqueName(const string category)
  {
   g_objectCounter++;
   return(g_prefix+category+"_"+IntegerToString(g_objectCounter));
  }

void RemoveQueuedName(string &queue[],const string name)
  {
   int size=ArraySize(queue);
   for(int i=0;i<size;i++)
     {
      if(queue[i]!=name) continue;
      for(int j=i;j<size-1;j++) queue[j]=queue[j+1];
      ArrayResize(queue,size-1);
      return;
     }
  }

void RegisterBoundedObject(string &queue[],const string name)
  {
   int size=ArraySize(queue);
   if(size>=PINE_MAX_OBJECTS)
     {
      // Pine 原指标分别设置了 max_lines/labels/boxes_count = 500。
      ObjectDelete(0,queue[0]);
      for(int i=0;i<size-1;i++) queue[i]=queue[i+1];
      size--;
      ArrayResize(queue,size);
     }
   ArrayResize(queue,size+1);
   queue[size]=name;
  }

void ResetObjectQueues()
  {
   ArrayResize(g_lineObjects,0);
   ArrayResize(g_textObjects,0);
   ArrayResize(g_boxObjects,0);
   ArrayResize(g_swingStructureEvents,0);
   ArrayResize(g_internalStructureEvents,0);
   ArrayResize(g_swingPointEvents,0);
   ArrayResize(g_equalHighEvents,0);
   ArrayResize(g_equalLowEvents,0);
  }

void DeleteObjectsByPrefix(const string prefix)
  {
   // Let the terminal filter by prefix. Iterating every chart object with
   // synchronous ObjectName() calls is prohibitively expensive on charts that
   // contain thousands of trade-history markers.
   ObjectsDeleteAll(0,prefix,-1,-1);
  }

void DeleteOtherIndicatorGenerations(const string keepPrefix)
  {
   if(keepPrefix=="SMC5_A_")
      ObjectsDeleteAll(0,"SMC5_B_",-1,-1);
   else if(keepPrefix=="SMC5_B_")
      ObjectsDeleteAll(0,"SMC5_A_",-1,-1);
  }

void DeleteAllIndicatorObjects()
  {
   DeleteObjectsByPrefix("SMC5_");
   ResetObjectQueues();
  }

void DeleteNamed(const string name)
  {
   if(ObjectFind(0,name)>=0)
     {
      ObjectDelete(0,name);
      RemoveQueuedName(g_lineObjects,name);
      RemoveQueuedName(g_textObjects,name);
      RemoveQueuedName(g_boxObjects,name);
     }
  }

void ShiftEventQueue(string &queue[])
  {
   int size=ArraySize(queue);
   if(size<=0) return;
   for(int i=0;i<size-1;i++) queue[i]=queue[i+1];
   ArrayResize(queue,size-1);
  }

void RetainLineTextEvent(string &queue[],const string root,const int maximum)
  {
   int size=ArraySize(queue);
   ArrayResize(queue,size+1);
   queue[size]=root;
   while(ArraySize(queue)>maximum)
     {
      string oldest=queue[0];
      DeleteNamed(oldest+"_LINE");
      DeleteNamed(oldest+"_TEXT");
      ShiftEventQueue(queue);
     }
  }

void RetainTextEvent(string &queue[],const string name,const int maximum)
  {
   int size=ArraySize(queue);
   ArrayResize(queue,size+1);
   queue[size]=name;
   while(ArraySize(queue)>maximum)
     {
      DeleteNamed(queue[0]);
      ShiftEventQueue(queue);
     }
  }

ENUM_LINE_STYLE LevelLineStyle(const SMCLevelStyle style)
  {
   if(style==SMC_LEVEL_DASHED) return(STYLE_DASH);
   if(style==SMC_LEVEL_DOTTED) return(STYLE_DOT);
   return(STYLE_SOLID);
  }

void CreateTrend(const string name,const datetime time1,const double price1,
                 const datetime time2,const double price2,const color clr,
                 const ENUM_LINE_STYLE style,const int width=1)
  {
   if(!g_allowDrawing) return;
   if(time1<=0 || time2<=0 || !IsValue(price1) || !IsValue(price2))
     { DeleteNamed(name); return; }
   bool created=(ObjectFind(0,name)<0);
   if(created)
     {
      if(!ObjectCreate(0,name,OBJ_TREND,0,time1,price1,time2,price2)) return;
     }
   else
     {
      ObjectMove(0,name,0,time1,price1);
      ObjectMove(0,name,1,time2,price2);
     }
   ObjectSetInteger(0,name,OBJPROP_COLOR,ReadableObjectColor(clr));
   ObjectSetInteger(0,name,OBJPROP_STYLE,style);
   ObjectSetInteger(0,name,OBJPROP_WIDTH,width);
   ObjectSetInteger(0,name,OBJPROP_RAY_LEFT,false);
   ObjectSetInteger(0,name,OBJPROP_RAY_RIGHT,false);
   ObjectSetInteger(0,name,OBJPROP_SELECTABLE,false);
   ObjectSetInteger(0,name,OBJPROP_HIDDEN,true);
   if(created) RegisterBoundedObject(g_lineObjects,name);
  }

void CreateText(const string name,const datetime when,const double price,const string text,
                const color clr,const int size,const ENUM_ANCHOR_POINT anchor)
  {
   if(!g_allowDrawing) return;
   if(when<=0 || !IsValue(price))
     { DeleteNamed(name); return; }
   bool created=(ObjectFind(0,name)<0);
   if(created)
     {
      if(!ObjectCreate(0,name,OBJ_TEXT,0,when,price)) return;
     }
   else ObjectMove(0,name,0,when,price);
   ObjectSetString(0,name,OBJPROP_TEXT,text);
   ObjectSetString(0,name,OBJPROP_FONT,"Microsoft YaHei");
   ObjectSetInteger(0,name,OBJPROP_FONTSIZE,size);
   ObjectSetInteger(0,name,OBJPROP_COLOR,ReadableObjectColor(clr));
   ObjectSetInteger(0,name,OBJPROP_ANCHOR,anchor);
   ObjectSetInteger(0,name,OBJPROP_SELECTABLE,false);
   ObjectSetInteger(0,name,OBJPROP_HIDDEN,true);
   if(created) RegisterBoundedObject(g_textObjects,name);
  }

void CreateRectangle(const string name,const datetime time1,const double top,
                     const datetime time2,const double bottom,const color clr,
                     const bool border=true)
  {
   if(!g_allowDrawing) return;
   if(time1<=0 || time2<=0 || !IsValue(top) || !IsValue(bottom))
     { DeleteNamed(name); return; }
   bool created=(ObjectFind(0,name)<0);
   if(created)
     {
      if(!ObjectCreate(0,name,OBJ_RECTANGLE,0,time1,top,time2,bottom)) return;
     }
   else
     {
      ObjectMove(0,name,0,time1,top);
      ObjectMove(0,name,1,time2,bottom);
     }
   ObjectSetInteger(0,name,OBJPROP_COLOR,clr);
   ObjectSetInteger(0,name,OBJPROP_STYLE,STYLE_SOLID);
   ObjectSetInteger(0,name,OBJPROP_WIDTH,border ? 1 : 0);
   ObjectSetInteger(0,name,OBJPROP_FILL,true);
   ObjectSetInteger(0,name,OBJPROP_BACK,true);
   ObjectSetInteger(0,name,OBJPROP_SELECTABLE,false);
   ObjectSetInteger(0,name,OBJPROP_HIDDEN,true);
   if(created) RegisterBoundedObject(g_boxObjects,name);
  }

datetime MidTimeByIndex(const int leftIndex,const int rightIndex)
  {
   int mid=(int)MathRound(0.5*(leftIndex+rightIndex));
   mid=MathMax(0,MathMin(ArraySize(g_rates)-1,mid));
   return(g_rates[mid].time);
  }

void DrawSwingLabel(const Pivot &pivot,const bool isHigh)
  {
   string tag;
   color clr;
   ENUM_ANCHOR_POINT anchor;
   if(isHigh)
     {
      tag=(!IsValue(pivot.lastLevel) || pivot.currentLevel>pivot.lastLevel) ? "HH" : "LH";
      clr=ThemeBearish(InpSwingBearColor);
      anchor=ANCHOR_LOWER;
     }
   else
     {
      tag=(!IsValue(pivot.lastLevel) || pivot.currentLevel<pivot.lastLevel) ? "LL" : "HL";
      clr=ThemeBullish(InpSwingBullColor);
      anchor=ANCHOR_UPPER;
     }
   string name=(InpMode==SMC_MODE_PRESENT ? g_prefix+"PRESENT_SWING_POINT" : UniqueName("SWING_POINT"));
   double offset=MathMax(10.0*_Point,
                         (pivot.barIndex>=0 && pivot.barIndex<ArraySize(g_atr) && IsValue(g_atr[pivot.barIndex]))
                         ? 0.08*g_atr[pivot.barIndex] : 0.0);
   double labelPrice=pivot.currentLevel+(isHigh ? offset : -offset);
   CreateText(name,pivot.barTime,labelPrice,tag,clr,(int)SMC_SIZE_SMALL,anchor);
   if(InpMode==SMC_MODE_HISTORICAL && g_allowDrawing)
      RetainTextEvent(g_swingPointEvents,name,EffectiveDensityLimit(InpSwingPointKeep));
  }

void DrawEqualHighLow(const Pivot &oldPivot,const double level,const int index,const bool equalHigh)
  {
   color clr=equalHigh ? ThemeBearish(InpSwingBearColor) : ThemeBullish(InpSwingBullColor);
   string tag=equalHigh ? "EQH" : "EQL";
   string root;
   if(InpMode==SMC_MODE_PRESENT)
      root=g_prefix+(equalHigh ? "PRESENT_EQH" : "PRESENT_EQL");
   else
      root=UniqueName(equalHigh ? "EQH" : "EQL");
   datetime currentTime=g_rates[index].time;
   CreateTrend(root+"_LINE",oldPivot.barTime,oldPivot.currentLevel,currentTime,level,clr,STYLE_DOT);
   CreateText(root+"_TEXT",MidTimeByIndex(oldPivot.barIndex,index),level,tag,clr,(int)InpEqualLabelSize,
              equalHigh ? ANCHOR_LOWER : ANCHOR_UPPER);
   if(InpMode==SMC_MODE_HISTORICAL && g_allowDrawing)
     {
      if(equalHigh)
         RetainLineTextEvent(g_equalHighEvents,root,EffectiveDensityLimit(InpEqualHighLowKeep));
      else
         RetainLineTextEvent(g_equalLowEvents,root,EffectiveDensityLimit(InpEqualHighLowKeep));
     }
  }

int HighestIndex(const int from,const int to,const bool parsed)
  {
   int result=from;
   double value=-DBL_MAX;
   for(int i=from;i<=to;i++)
     {
      double candidate=(parsed ? g_parsedHigh[i] : g_rates[i].high);
      if(candidate>value) { value=candidate; result=i; }
     }
   return(result);
  }

int LowestIndex(const int from,const int to,const bool parsed)
  {
   int result=from;
   double value=DBL_MAX;
   for(int i=from;i<=to;i++)
     {
      double candidate=(parsed ? g_parsedLow[i] : g_rates[i].low);
      if(candidate<value) { value=candidate; result=i; }
     }
   return(result);
  }

int CalculateLeg(const int size,const int index,const int previousLeg)
  {
   if(size<1 || index<size) return(previousLeg);
   double highest=-DBL_MAX;
   double lowest=DBL_MAX;
   for(int i=index-size+1;i<=index;i++)
     {
      highest=MathMax(highest,g_rates[i].high);
      lowest=MathMin(lowest,g_rates[i].low);
     }
   bool newLegHigh=(g_rates[index-size].high>highest);
   bool newLegLow=(g_rates[index-size].low<lowest);
   if(newLegHigh) return(BEARISH_LEG);
   if(newLegLow) return(BULLISH_LEG);
   return(previousLeg);
  }

void UpdatePivot(Pivot &pivot,const int pivotIndex,const bool isLow,
                 const bool equalHighLow,const bool internal)
  {
   double level=(isLow ? g_rates[pivotIndex].low : g_rates[pivotIndex].high);
   pivot.lastLevel=pivot.currentLevel;
   pivot.currentLevel=level;
   pivot.crossed=false;
   pivot.barTime=g_rates[pivotIndex].time;
   pivot.barIndex=pivotIndex;

   if(!equalHighLow && !internal)
     {
      if(isLow)
        {
         g_trailing.bottom=level;
         g_trailing.barTime=pivot.barTime;
         g_trailing.barIndex=pivot.barIndex;
         g_trailing.lastBottomTime=pivot.barTime;
        }
      else
        {
         g_trailing.top=level;
         g_trailing.barTime=pivot.barTime;
         g_trailing.barIndex=pivot.barIndex;
         g_trailing.lastTopTime=pivot.barTime;
        }
     }
  }

void GetCurrentStructure(const int size,const bool equalHighLow,const bool internal,const int index)
  {
   int oldLeg=(equalHighLow ? g_equalLeg : (internal ? g_internalLeg : g_swingLeg));
   int currentLeg=CalculateLeg(size,index,oldLeg);
   bool newPivot=(currentLeg!=oldLeg);
   bool pivotLow=(currentLeg-oldLeg==1);
   bool pivotHigh=(currentLeg-oldLeg==-1);
   if(equalHighLow) g_equalLeg=currentLeg;
   else if(internal) g_internalLeg=currentLeg;
   else g_swingLeg=currentLeg;
   if(!newPivot || (!pivotLow && !pivotHigh)) return;

   int pivotIndex=index-size;
   Pivot oldPivot;
   if(pivotLow)
     {
      if(equalHighLow) oldPivot=g_equalLow;
      else if(internal) oldPivot=g_internalLow;
      else oldPivot=g_swingLow;

      if(equalHighLow && IsValue(oldPivot.currentLevel) && IsValue(g_atr[index]) &&
         MathAbs(oldPivot.currentLevel-g_rates[pivotIndex].low)<InpEqualThreshold*g_atr[index])
        {
         DrawEqualHighLow(oldPivot,g_rates[pivotIndex].low,pivotIndex,false);
         g_alerts.equalLows=true;
        }

      if(equalHighLow) UpdatePivot(g_equalLow,pivotIndex,true,true,false);
      else if(internal) UpdatePivot(g_internalLow,pivotIndex,true,false,true);
      else
        {
         UpdatePivot(g_swingLow,pivotIndex,true,false,false);
         if(InpShowSwingPoints) DrawSwingLabel(g_swingLow,false);
        }
     }
   else if(pivotHigh)
     {
      if(equalHighLow) oldPivot=g_equalHigh;
      else if(internal) oldPivot=g_internalHigh;
      else oldPivot=g_swingHigh;

      if(equalHighLow && IsValue(oldPivot.currentLevel) && IsValue(g_atr[index]) &&
         MathAbs(oldPivot.currentLevel-g_rates[pivotIndex].high)<InpEqualThreshold*g_atr[index])
        {
         DrawEqualHighLow(oldPivot,g_rates[pivotIndex].high,pivotIndex,true);
         g_alerts.equalHighs=true;
        }

      if(equalHighLow) UpdatePivot(g_equalHigh,pivotIndex,false,true,false);
      else if(internal) UpdatePivot(g_internalHigh,pivotIndex,false,false,true);
      else
        {
         UpdatePivot(g_swingHigh,pivotIndex,false,false,false);
         if(InpShowSwingPoints) DrawSwingLabel(g_swingHigh,true);
        }
     }
  }

void DrawStructure(const Pivot &pivot,const string tag,const color clr,const bool internal,
                   const bool bullish,const int currentIndex)
  {
   string root;
   if(InpMode==SMC_MODE_PRESENT)
      root=g_prefix+"PRESENT_STRUCTURE_"+(internal ? "INTERNAL_" : "SWING_")+(bullish ? "BULL" : "BEAR");
   else
      root=UniqueName(internal ? "INTERNAL_STRUCTURE" : "SWING_STRUCTURE");
   datetime now=g_rates[currentIndex].time;
   CreateTrend(root+"_LINE",pivot.barTime,pivot.currentLevel,now,pivot.currentLevel,clr,
               internal ? STYLE_DASH : STYLE_SOLID,internal ? 1 : 2);
   CreateText(root+"_TEXT",MidTimeByIndex(pivot.barIndex,currentIndex),pivot.currentLevel,tag,clr,
              (int)(internal ? InpInternalStructureSize : InpSwingStructureSize),
              bullish ? ANCHOR_LOWER : ANCHOR_UPPER);
   if(InpMode==SMC_MODE_HISTORICAL && g_allowDrawing)
     {
      if(internal)
         RetainLineTextEvent(g_internalStructureEvents,root,EffectiveDensityLimit(InpInternalStructureKeep));
      else
         RetainLineTextEvent(g_swingStructureEvents,root,EffectiveDensityLimit(InpSwingStructureKeep));
     }
  }

void PrependOrderBlock(OrderBlock &items[],const OrderBlock &value)
  {
   int size=ArraySize(items);
   if(size>=MAX_OB_STORE) size=MAX_OB_STORE-1;
   ArrayResize(items,size+1);
   for(int i=size;i>0;i--) items[i]=items[i-1];
   items[0]=value;
  }

void StoreOrderBlock(const Pivot &pivot,const bool internal,const int bias,const int currentIndex)
  {
   if((!internal && !InpShowSwingOrderBlocks) || (internal && !InpShowInternalOrderBlocks)) return;
   int from=MathMax(0,pivot.barIndex);
   int to=MathMax(from,currentIndex-1); // Pine array.slice excludes the current bar.
   int parsedIndex=(bias==BEARISH ? HighestIndex(from,to,true) : LowestIndex(from,to,true));
   OrderBlock block;
   block.barHigh=g_parsedHigh[parsedIndex];
   block.barLow=g_parsedLow[parsedIndex];
   block.barTime=g_rates[parsedIndex].time;
   block.bias=bias;
   if(internal) PrependOrderBlock(g_internalOrderBlocks,block);
   else PrependOrderBlock(g_swingOrderBlocks,block);
  }

bool FilterMatches(const SMCStructureFilter filter,const string tag)
  {
   return(filter==SMC_STRUCTURE_ALL ||
          (filter==SMC_STRUCTURE_BOS && tag!="CHoCH") ||
          (filter==SMC_STRUCTURE_CHOCH && tag=="CHoCH"));
  }

bool CrossOver(const int index,const double level,const double previousLevel)
  {
   if(index<1 || !IsValue(level) || !IsValue(previousLevel)) return(false);
   return(g_rates[index].close>level && g_rates[index-1].close<=previousLevel);
  }

bool CrossUnder(const int index,const double level,const double previousLevel)
  {
   if(index<1 || !IsValue(level) || !IsValue(previousLevel)) return(false);
   return(g_rates[index].close<level && g_rates[index-1].close>=previousLevel);
  }

void DisplayStructure(const bool internal,const int index,
                      const double previousHighLevel,const double previousLowLevel)
  {
   bool bullishBar=true;
   bool bearishBar=true;
   if(InpInternalConfluence)
     {
      // Preserved exactly from Pine: min(close, open - low), not min(close,open)-low.
      bullishBar=(g_rates[index].high-MathMax(g_rates[index].close,g_rates[index].open)>
                  MathMin(g_rates[index].close,g_rates[index].open-g_rates[index].low));
      bearishBar=(g_rates[index].high-MathMax(g_rates[index].close,g_rates[index].open)<
                  MathMin(g_rates[index].close,g_rates[index].open-g_rates[index].low));
     }

   Pivot highPivot=(internal ? g_internalHigh : g_swingHigh);
   bool extraHigh=(!internal || (highPivot.currentLevel!=g_swingHigh.currentLevel && bullishBar));
   if(CrossOver(index,highPivot.currentLevel,previousHighLevel) && !highPivot.crossed && extraHigh)
     {
      string tag=((internal ? g_internalTrend : g_swingTrend)==BEARISH ? "CHoCH" : "BOS");
      if(internal)
        {
         g_alerts.internalBullishCHoCH=(tag=="CHoCH");
         g_alerts.internalBullishBOS=(tag=="BOS");
         g_internalHigh.crossed=true;
         g_internalTrend=BULLISH;
        }
      else
        {
         g_alerts.swingBullishCHoCH=(tag=="CHoCH");
         g_alerts.swingBullishBOS=(tag=="BOS");
         g_swingHigh.crossed=true;
         g_swingTrend=BULLISH;
        }
      bool display=(internal ? (InpShowInternals && FilterMatches(InpInternalBullFilter,tag))
                             : (InpShowStructure && FilterMatches(InpSwingBullFilter,tag)));
      color clr=(InpTheme==SMC_THEME_MONOCHROME ? MONO_BULLISH :
                 (internal ? InpInternalBullColor : InpSwingBullColor));
      if(display) DrawStructure(highPivot,tag,clr,internal,true,index);
      if((internal && InpShowInternalOrderBlocks) || (!internal && InpShowSwingOrderBlocks))
         StoreOrderBlock(highPivot,internal,BULLISH,index);
     }

   Pivot lowPivot=(internal ? g_internalLow : g_swingLow);
   bool extraLow=(!internal || (lowPivot.currentLevel!=g_swingLow.currentLevel && bearishBar));
   if(CrossUnder(index,lowPivot.currentLevel,previousLowLevel) && !lowPivot.crossed && extraLow)
     {
      string tag=((internal ? g_internalTrend : g_swingTrend)==BULLISH ? "CHoCH" : "BOS");
      if(internal)
        {
         g_alerts.internalBearishCHoCH=(tag=="CHoCH");
         g_alerts.internalBearishBOS=(tag=="BOS");
         g_internalLow.crossed=true;
         g_internalTrend=BEARISH;
        }
      else
        {
         g_alerts.swingBearishCHoCH=(tag=="CHoCH");
         g_alerts.swingBearishBOS=(tag=="BOS");
         g_swingLow.crossed=true;
         g_swingTrend=BEARISH;
        }
      bool display=(internal ? (InpShowInternals && FilterMatches(InpInternalBearFilter,tag))
                             : (InpShowStructure && FilterMatches(InpSwingBearFilter,tag)));
      color clr=(InpTheme==SMC_THEME_MONOCHROME ? MONO_BEARISH :
                 (internal ? InpInternalBearColor : InpSwingBearColor));
      if(display) DrawStructure(lowPivot,tag,clr,internal,false,index);
      if((internal && InpShowInternalOrderBlocks) || (!internal && InpShowSwingOrderBlocks))
         StoreOrderBlock(lowPivot,internal,BEARISH,index);
     }
  }

void RemoveOrderBlock(OrderBlock &items[],const int index)
  {
   int size=ArraySize(items);
   for(int i=index;i<size-1;i++) items[i]=items[i+1];
   ArrayResize(items,size-1);
  }

void DeleteOrderBlocks(const bool internal,const int index)
  {
   double bearishSource=(InpOrderBlockMitigation==SMC_OB_CLOSE ? g_rates[index].close : g_rates[index].high);
   double bullishSource=(InpOrderBlockMitigation==SMC_OB_CLOSE ? g_rates[index].close : g_rates[index].low);
   if(internal)
     {
      for(int i=ArraySize(g_internalOrderBlocks)-1;i>=0;i--)
        {
         bool crossed=false;
         if(bearishSource>g_internalOrderBlocks[i].barHigh && g_internalOrderBlocks[i].bias==BEARISH)
           { crossed=true; g_alerts.internalBearishOrderBlock=true; }
         else if(bullishSource<g_internalOrderBlocks[i].barLow && g_internalOrderBlocks[i].bias==BULLISH)
           { crossed=true; g_alerts.internalBullishOrderBlock=true; }
         if(crossed) RemoveOrderBlock(g_internalOrderBlocks,i);
        }
     }
   else
     {
      for(int i=ArraySize(g_swingOrderBlocks)-1;i>=0;i--)
        {
         bool crossed=false;
         if(bearishSource>g_swingOrderBlocks[i].barHigh && g_swingOrderBlocks[i].bias==BEARISH)
           { crossed=true; g_alerts.swingBearishOrderBlock=true; }
         else if(bullishSource<g_swingOrderBlocks[i].barLow && g_swingOrderBlocks[i].bias==BULLISH)
           { crossed=true; g_alerts.swingBullishOrderBlock=true; }
         if(crossed) RemoveOrderBlock(g_swingOrderBlocks,i);
        }
     }
  }

void DeleteBoxSlots(const string root,const int firstUnused,const int maximum)
  {
   for(int i=firstUnused;i<maximum;i++)
     {
       string name=g_prefix+root+IntegerToString(i);
       DeleteNamed(name);
       DeleteNamed(name+"_TEXT");
       DeleteNamed(name+"_TOP_LINE");
       DeleteNamed(name+"_BOTTOM_LINE");
     }
  }

void DrawOrderBlocks(const bool internal,const datetime rightTime)
  {
   int count=(internal ? MathMin(InpInternalOrderBlocksCount,ArraySize(g_internalOrderBlocks))
                       : MathMin(InpSwingOrderBlocksCount,ArraySize(g_swingOrderBlocks)));
   int maximum=(internal ? MathMax(1,InpInternalOrderBlocksCount) : MathMax(1,InpSwingOrderBlocksCount));
   string root=(internal ? "INTERNAL_OB_" : "SWING_OB_");
   for(int i=0;i<count;i++)
     {
      OrderBlock block=(internal ? g_internalOrderBlocks[i] : g_swingOrderBlocks[i]);
      color clr;
      if(InpTheme==SMC_THEME_MONOCHROME)
         clr=(block.bias==BEARISH ? MONO_BEARISH : MONO_BULLISH);
      else if(internal)
         clr=(block.bias==BEARISH ? InpInternalBearishOBColor : InpInternalBullishOBColor);
      else
         clr=(block.bias==BEARISH ? InpSwingBearishOBColor : InpSwingBullishOBColor);
      string name=g_prefix+root+IntegerToString(i);
      color fillColor=TransparentColor(clr,InpGraphicsTransparency);
      CreateRectangle(name,block.barTime,block.barHigh,rightTime,block.barLow,fillColor,false);
      ENUM_LINE_STYLE edgeStyle=(internal ? STYLE_DOT : STYLE_SOLID);
      CreateTrend(name+"_TOP_LINE",block.barTime,block.barHigh,rightTime,block.barHigh,clr,edgeStyle);
      CreateTrend(name+"_BOTTOM_LINE",block.barTime,block.barLow,rightTime,block.barLow,clr,edgeStyle);

      datetime labelTime=block.barTime+(datetime)((rightTime-block.barTime)/4);
      double labelPrice=0.5*(block.barHigh+block.barLow);
      CreateText(name+"_TEXT",labelTime,labelPrice,"订单块OB",clr,(int)InpBlockLabelSize,ANCHOR_CENTER);
     }
   DeleteBoxSlots(root,count,maximum+20);
  }

void RemoveFairValueGap(const int index)
  {
   DeleteNamed(g_fairValueGaps[index].topBox);
   DeleteNamed(g_fairValueGaps[index].bottomBox);
   DeleteNamed(g_fairValueGaps[index].labelName);
   DeleteNamed(g_fairValueGaps[index].topLine);
   DeleteNamed(g_fairValueGaps[index].middleLine);
   DeleteNamed(g_fairValueGaps[index].bottomLine);
   int size=ArraySize(g_fairValueGaps);
   for(int i=index;i<size-1;i++) g_fairValueGaps[i]=g_fairValueGaps[i+1];
   ArrayResize(g_fairValueGaps,size-1);
  }

void DeleteFairValueGaps(const int index)
  {
   for(int i=ArraySize(g_fairValueGaps)-1;i>=0;i--)
     {
      if((g_rates[index].low<g_fairValueGaps[i].bottom && g_fairValueGaps[i].bias==BULLISH) ||
         (g_rates[index].high>g_fairValueGaps[i].top && g_fairValueGaps[i].bias==BEARISH))
         RemoveFairValueGap(i);
     }
  }

void PrependFairValueGap(const FairValueGap &value)
  {
   int size=ArraySize(g_fairValueGaps);
   if(size>=MAX_FVG_STORE)
     {
      RemoveFairValueGap(size-1);
      size=ArraySize(g_fairValueGaps);
     }
   ArrayResize(g_fairValueGaps,size+1);
   for(int i=size;i>0;i--) g_fairValueGaps[i]=g_fairValueGaps[i-1];
   g_fairValueGaps[0]=value;
  }

ENUM_TIMEFRAMES EffectiveTimeframe(const ENUM_TIMEFRAMES requested)
  {
   return(requested==PERIOD_CURRENT ? (ENUM_TIMEFRAMES)_Period : requested);
  }

void DrawFairValueGaps(const int index)
  {
   ENUM_TIMEFRAMES tf=EffectiveTimeframe(InpFVGTimeframe);
   double lastClose;
   double lastOpen;
   datetime lastTime;
   double currentHigh;
   double currentLow;
   datetime currentTime;
   double last2High;
   double last2Low;

   if(tf==(ENUM_TIMEFRAMES)_Period)
     {
      if(index<2) return;
      lastClose=g_rates[index-1].close;
      lastOpen=g_rates[index-1].open;
      lastTime=g_rates[index-1].time;
      currentHigh=g_rates[index].high;
      currentLow=g_rates[index].low;
      currentTime=g_rates[index].time;
      last2High=g_rates[index-2].high;
      last2Low=g_rates[index-2].low;
     }
   else
     {
      int shift=iBarShift(_Symbol,tf,g_rates[index].time,false);
      if(shift<0) return;
      currentTime=iTime(_Symbol,tf,shift);
      if(currentTime==g_lastFvgMtfPeriod) return;
      g_lastFvgMtfPeriod=currentTime;
      if(shift+2>=Bars(_Symbol,tf)) return;
      lastClose=iClose(_Symbol,tf,shift+1);
      lastOpen=iOpen(_Symbol,tf,shift+1);
      lastTime=iTime(_Symbol,tf,shift+1);
      currentHigh=iHigh(_Symbol,tf,shift);
      currentLow=iLow(_Symbol,tf,shift);
      last2High=iHigh(_Symbol,tf,shift+2);
      last2Low=iLow(_Symbol,tf,shift+2);
     }
   if(lastOpen==0.0) return;

   double barDeltaPercent=(lastClose-lastOpen)/(lastOpen*100.0);
   g_fvgCum+=MathAbs(barDeltaPercent);
   g_fvgSamples++;
   double threshold=(InpAutoFVGThreshold && g_fvgSamples>0 ? g_fvgCum/(double)g_fvgSamples*2.0 : 0.0);
   bool bullish=(currentLow>last2High && lastClose>last2High && barDeltaPercent>threshold);
   bool bearish=(currentHigh<last2Low && lastClose<last2Low && -barDeltaPercent>threshold);
   int chartSeconds=PeriodSeconds((ENUM_TIMEFRAMES)_Period);
   if(chartSeconds<=0) chartSeconds=60;
   datetime rightTime=currentTime+(datetime)(MathMax(0,InpFVGExtend)*chartSeconds);

   if(bullish)
     {
      FairValueGap gap;
      gap.top=currentLow;
      gap.bottom=last2High;
      gap.bias=BULLISH;
      string root=UniqueName("BULL_FVG");
      gap.topBox=root+"_TOP";
      gap.bottomBox=root+"_BOTTOM";
      gap.labelName=root+"_TEXT";
      gap.topLine=root+"_TOP_LINE";
      gap.middleLine=root+"_MID_LINE";
      gap.bottomLine=root+"_BOTTOM_LINE";
      color clr=ThemeBullish(InpBullishFVGColor);
      gap.leftTime=lastTime;
      gap.rightTime=rightTime;
      gap.visualTop=currentLow;
      gap.visualBottom=last2High;
      gap.drawColor=clr;
      PrependFairValueGap(gap);
      g_alerts.bullishFairValueGap=true;
     }
   if(bearish)
     {
      FairValueGap gap;
      // Field order deliberately follows fairValueGap.new(currentHigh,last2Low,...)
      // in the Pine source, even though the names appear geometrically reversed.
      gap.top=currentHigh;
      gap.bottom=last2Low;
      gap.bias=BEARISH;
      string root=UniqueName("BEAR_FVG");
      gap.topBox=root+"_TOP";
      gap.bottomBox=root+"_BOTTOM";
      gap.labelName=root+"_TEXT";
      gap.topLine=root+"_TOP_LINE";
      gap.middleLine=root+"_MID_LINE";
      gap.bottomLine=root+"_BOTTOM_LINE";
      color clr=ThemeBearish(InpBearishFVGColor);
      gap.leftTime=lastTime;
      gap.rightTime=rightTime;
      gap.visualTop=last2Low;
      gap.visualBottom=currentHigh;
      gap.drawColor=clr;
      PrependFairValueGap(gap);
      g_alerts.bearishFairValueGap=true;
     }
  }

double FairValueGapDistance(const FairValueGap &gap,const double price)
  {
   double high=MathMax(gap.visualTop,gap.visualBottom);
   double low=MathMin(gap.visualTop,gap.visualBottom);
   if(price>=low && price<=high) return(0.0);
   return(MathMin(MathAbs(price-high),MathAbs(price-low)));
  }

void SelectClosestFairValueGaps(bool &selected[],const int bias,const int maximum,const double price)
  {
   int total=ArraySize(g_fairValueGaps);
   for(int slot=0;slot<maximum;slot++)
     {
      int best=-1;
      double bestDistance=DBL_MAX;
      for(int i=0;i<total;i++)
        {
         if(selected[i] || g_fairValueGaps[i].bias!=bias) continue;
         double distance=FairValueGapDistance(g_fairValueGaps[i],price);
         if(distance<bestDistance)
           {
            best=i;
            bestDistance=distance;
           }
        }
      if(best<0) return;
      selected[best]=true;
     }
  }

void DrawActiveFairValueGaps()
  {
   int total=ArraySize(g_fairValueGaps);
   if(total<=0) return;
   bool selected[];
   ArrayResize(selected,total);
   for(int i=0;i<total;i++) selected[i]=false;

   if(InpDisplayDensity==SMC_DENSITY_FULL)
     {
      for(int i=0;i<total;i++) selected[i]=true;
     }
   else
     {
      int maximum=EffectiveDensityLimit(InpFVGKeepEachSide);
      double price=g_rates[ArraySize(g_rates)-1].close;
      SelectClosestFairValueGaps(selected,BULLISH,maximum,price);
      SelectClosestFairValueGaps(selected,BEARISH,maximum,price);
     }

   // Oldest first, newest last: recent active gaps stay visually on top.
   for(int i=total-1;i>=0;i--)
     {
      if(!selected[i])
        {
         DeleteNamed(g_fairValueGaps[i].topBox);
         DeleteNamed(g_fairValueGaps[i].bottomBox);
         DeleteNamed(g_fairValueGaps[i].labelName);
         DeleteNamed(g_fairValueGaps[i].topLine);
         DeleteNamed(g_fairValueGaps[i].middleLine);
         DeleteNamed(g_fairValueGaps[i].bottomLine);
         continue;
        }
      FairValueGap gap=g_fairValueGaps[i];
      double middle=0.5*(gap.visualTop+gap.visualBottom);
      color fillColor=TransparentColor(gap.drawColor,InpGraphicsTransparency);
      CreateRectangle(gap.topBox,gap.leftTime,gap.visualTop,gap.rightTime,gap.visualBottom,fillColor,false);
      CreateTrend(gap.topLine,gap.leftTime,gap.visualTop,gap.rightTime,gap.visualTop,gap.drawColor,STYLE_SOLID);
      CreateTrend(gap.middleLine,gap.leftTime,middle,gap.rightTime,middle,gap.drawColor,STYLE_DOT);
      CreateTrend(gap.bottomLine,gap.leftTime,gap.visualBottom,gap.rightTime,gap.visualBottom,gap.drawColor,STYLE_SOLID);
      datetime labelTime=gap.leftTime+(datetime)((gap.rightTime-gap.leftTime)/2);
      CreateText(gap.labelName,labelTime,middle,"FVG",gap.drawColor,(int)InpBlockLabelSize,ANCHOR_CENTER);
     }
  }

void UpdateTrailingExtremes(const int index)
  {
   if(IsValue(g_trailing.top))
     {
      g_trailing.top=MathMax(g_rates[index].high,g_trailing.top);
      if(g_trailing.top==g_rates[index].high) g_trailing.lastTopTime=g_rates[index].time;
     }
   if(IsValue(g_trailing.bottom))
     {
      g_trailing.bottom=MathMin(g_rates[index].low,g_trailing.bottom);
      if(g_trailing.bottom==g_rates[index].low) g_trailing.lastBottomTime=g_rates[index].time;
     }
  }

void DrawHighLowSwings(const int lastIndex)
  {
   if(!IsValue(g_trailing.top) || !IsValue(g_trailing.bottom)) return;
   int seconds=PeriodSeconds((ENUM_TIMEFRAMES)_Period);
   if(seconds<=0) seconds=60;
   datetime rightTime=g_rates[lastIndex].time+(datetime)(20*seconds);
   datetime textTime=rightTime-(datetime)(3*seconds);
   color bear=ThemeBearish(InpSwingBearColor);
   color bull=ThemeBullish(InpSwingBullColor);
   CreateTrend(g_prefix+"STRONG_WEAK_TOP_LINE",g_trailing.lastTopTime,g_trailing.top,rightTime,g_trailing.top,bear,STYLE_SOLID);
   string topText=(g_swingTrend==BEARISH ? "强高 Strong High " : "弱高 Weak High ")+DoubleToString(g_trailing.top,_Digits);
   CreateText(g_prefix+"STRONG_WEAK_TOP_TEXT",textTime,g_trailing.top,
              topText,bear,(int)SMC_SIZE_TINY,ANCHOR_RIGHT);
   CreateTrend(g_prefix+"STRONG_WEAK_BOTTOM_LINE",g_trailing.lastBottomTime,g_trailing.bottom,rightTime,g_trailing.bottom,bull,STYLE_SOLID);
   string bottomText=(g_swingTrend==BULLISH ? "强低 Strong Low " : "弱低 Weak Low ")+DoubleToString(g_trailing.bottom,_Digits);
   CreateText(g_prefix+"STRONG_WEAK_BOTTOM_TEXT",textTime,g_trailing.bottom,
              bottomText,bull,(int)SMC_SIZE_TINY,ANCHOR_RIGHT);
  }

void DrawZone(const string root,const double labelLevel,const datetime labelTime,
              const double top,const double bottom,const string tag,const color clr,
              const ENUM_ANCHOR_POINT anchor,const datetime rightTime)
  {
   color fillColor=TransparentColor(clr,InpGraphicsTransparency);
   CreateRectangle(g_prefix+root+"_BOX",g_trailing.barTime,top,rightTime,bottom,fillColor,false);
   CreateText(g_prefix+root+"_TEXT",labelTime,labelLevel,tag,clr,(int)SMC_SIZE_SMALL,anchor);
  }

void DrawPremiumDiscountZones(const int lastIndex)
  {
   if(!IsValue(g_trailing.top) || !IsValue(g_trailing.bottom)) return;
   datetime rightTime=g_rates[lastIndex].time;
   datetime labelTime=g_trailing.barTime+(datetime)(0.80*(rightTime-g_trailing.barTime));
   color premium=ThemeBearish(InpPremiumZoneColor);
   color discount=ThemeBullish(InpDiscountZoneColor);
   DrawZone("PREMIUM",g_trailing.top,labelTime,g_trailing.top,
            0.95*g_trailing.top+0.05*g_trailing.bottom,"溢价区 Premium",premium,ANCHOR_LOWER,rightTime);
   double equilibrium=0.5*(g_trailing.top+g_trailing.bottom);
   DrawZone("EQUILIBRIUM",equilibrium,labelTime,
            0.525*g_trailing.top+0.475*g_trailing.bottom,
            0.525*g_trailing.bottom+0.475*g_trailing.top,
            "均衡区 Equilibrium",InpEquilibriumZoneColor,ANCHOR_CENTER,rightTime);
   DrawZone("DISCOUNT",g_trailing.bottom,labelTime,
            0.95*g_trailing.bottom+0.05*g_trailing.top,g_trailing.bottom,
            "折价区 Discount",discount,ANCHOR_UPPER,rightTime);
  }

bool HigherTimeframe(const ENUM_TIMEFRAMES timeframe)
  {
   return(PeriodSeconds((ENUM_TIMEFRAMES)_Period)>PeriodSeconds(timeframe));
  }

int MtfLevelSlot(const string code)
  {
   if(code=="D") return(0);
   if(code=="W") return(1);
   return(2);
  }

bool RefreshMtfLevelSnapshot(const int slot,const ENUM_TIMEFRAMES timeframe,const int lastIndex)
  {
   MqlRates periods[];
   ArraySetAsSeries(periods,false);
   int copied=CopyRates(_Symbol,timeframe,0,2,periods);
   if(copied<2) return(false);

   datetime currentPeriodTime=periods[1].time;
   if(g_mtfLevelCache[slot].valid &&
      g_mtfLevelCache[slot].currentPeriodTime==currentPeriodTime)
      return(true);

   MqlRates previous=periods[0];
   int topIndex=-1;
   int bottomIndex=-1;
   for(int i=lastIndex;i>=0;i--)
     {
      datetime barTime=g_rates[i].time;
      if(barTime>=currentPeriodTime) continue;
      if(barTime<previous.time) break;
      if(topIndex<0 || g_rates[i].high>g_rates[topIndex].high) topIndex=i;
      if(bottomIndex<0 || g_rates[i].low<g_rates[bottomIndex].low) bottomIndex=i;
     }

   g_mtfLevelCache[slot].valid=true;
   g_mtfLevelCache[slot].currentPeriodTime=currentPeriodTime;
   g_mtfLevelCache[slot].high=previous.high;
   g_mtfLevelCache[slot].low=previous.low;
   g_mtfLevelCache[slot].highTime=(topIndex>=0 ? g_rates[topIndex].time : previous.time);
   g_mtfLevelCache[slot].lowTime=(bottomIndex>=0 ? g_rates[bottomIndex].time : previous.time);
   return(true);
  }

void DrawLevels(const string code,const ENUM_TIMEFRAMES timeframe,const SMCLevelStyle style,
                 const color clr,const int lastIndex)
  {
   bool sameTimeframe=((ENUM_TIMEFRAMES)_Period==timeframe);
   double parsedTop;
   double parsedBottom;
   datetime parsedTopTime;
   datetime parsedBottomTime;
   if(sameTimeframe)
     {
      parsedTop=g_rates[lastIndex].high;
      parsedBottom=g_rates[lastIndex].low;
      parsedTopTime=g_rates[lastIndex].time;
      parsedBottomTime=g_rates[lastIndex].time;
     }
   else
     {
      int slot=MtfLevelSlot(code);
      if(!RefreshMtfLevelSnapshot(slot,timeframe,lastIndex)) return;
      parsedTop=g_mtfLevelCache[slot].high;
      parsedBottom=g_mtfLevelCache[slot].low;
      parsedTopTime=g_mtfLevelCache[slot].highTime;
      parsedBottomTime=g_mtfLevelCache[slot].lowTime;
     }
   int seconds=PeriodSeconds((ENUM_TIMEFRAMES)_Period);
   if(seconds<=0) seconds=60;
   datetime rightTime=g_rates[lastIndex].time+(datetime)(20*seconds);
   string root=g_prefix+"LEVEL_"+code;
   string highLabel;
   string lowLabel;
   if(code=="D")
     {
      highLabel="昨日高点 PDH";
      lowLabel="昨日低点 PDL";
     }
   else if(code=="W")
     {
      highLabel="上周高点 PWH";
      lowLabel="上周低点 PWL";
     }
   else
     {
      highLabel="上月高点 PMH";
      lowLabel="上月低点 PML";
     }
   CreateTrend(root+"_HIGH_LINE",parsedTopTime,parsedTop,rightTime,parsedTop,clr,LevelLineStyle(style));
   CreateText(root+"_HIGH_TEXT",rightTime,parsedTop,highLabel+" "+DoubleToString(parsedTop,_Digits),clr,(int)SMC_SIZE_SMALL,ANCHOR_LEFT);
   CreateTrend(root+"_LOW_LINE",parsedBottomTime,parsedBottom,rightTime,parsedBottom,clr,LevelLineStyle(style));
   CreateText(root+"_LOW_TEXT",rightTime,parsedBottom,lowLabel+" "+DoubleToString(parsedBottom,_Digits),clr,(int)SMC_SIZE_SMALL,ANCHOR_LEFT);
  }

void ResizeCalculationArrays(const int count)
  {
   ArrayResize(g_atr,count);
   ArrayResize(g_parsedHigh,count);
   ArrayResize(g_parsedLow,count);
  }

void CalculateVolatilityBar(const int index)
  {
   double tr=(index==0 ? g_rates[index].high-g_rates[index].low :
              MathMax(g_rates[index].high-g_rates[index].low,
                      MathMax(MathAbs(g_rates[index].high-g_rates[index-1].close),
                              MathAbs(g_rates[index].low-g_rates[index-1].close))));
   g_cumulativeTR+=tr;
   g_volatilitySamples++;

   double atr=EMPTY_VALUE;
   if(g_volatilitySamples==200)
      atr=g_cumulativeTR/200.0;
   else if(g_volatilitySamples>200 && index>0 && IsValue(g_atr[index-1]))
      atr=(g_atr[index-1]*199.0+tr)/200.0;
   g_atr[index]=atr;

   double volatility=(InpOrderBlockFilter==SMC_OB_ATR ? atr :
                      (g_volatilitySamples>0 ? g_cumulativeTR/(double)g_volatilitySamples : EMPTY_VALUE));
   bool highVolatility=(IsValue(volatility) &&
                        (g_rates[index].high-g_rates[index].low)>=2.0*volatility);
   g_parsedHigh[index]=(highVolatility ? g_rates[index].low : g_rates[index].high);
   g_parsedLow[index]=(highVolatility ? g_rates[index].high : g_rates[index].low);
  }

void AddAlertMessage(string &messages[],const string message)
  {
   int size=ArraySize(messages);
   ArrayResize(messages,size+1);
   messages[size]=message;
  }

void FireAlerts(const datetime latestTime)
  {
   if(!InpEnableAlerts || latestTime==g_lastAlertBar) return;
   string messages[];
   ArrayResize(messages,0);
   if(g_alerts.internalBullishBOS) AddAlertMessage(messages,"Internal Bullish BOS formed");
   if(g_alerts.internalBullishCHoCH) AddAlertMessage(messages,"Internal Bullish CHoCH formed");
   if(g_alerts.internalBearishBOS) AddAlertMessage(messages,"Internal Bearish BOS formed");
   if(g_alerts.internalBearishCHoCH) AddAlertMessage(messages,"Internal Bearish CHoCH formed");
   if(g_alerts.swingBullishBOS) AddAlertMessage(messages,"Bullish BOS formed");
   if(g_alerts.swingBullishCHoCH) AddAlertMessage(messages,"Bullish CHoCH formed");
   if(g_alerts.swingBearishBOS) AddAlertMessage(messages,"Bearish BOS formed");
   if(g_alerts.swingBearishCHoCH) AddAlertMessage(messages,"Bearish CHoCH formed");
   if(g_alerts.internalBullishOrderBlock) AddAlertMessage(messages,"Price broke bullish internal OB");
   if(g_alerts.internalBearishOrderBlock) AddAlertMessage(messages,"Price broke bearish internal OB");
   if(g_alerts.swingBullishOrderBlock) AddAlertMessage(messages,"Price broke bullish swing OB");
   if(g_alerts.swingBearishOrderBlock) AddAlertMessage(messages,"Price broke bearish swing OB");
   if(g_alerts.equalHighs) AddAlertMessage(messages,"Equal highs detected");
   if(g_alerts.equalLows) AddAlertMessage(messages,"Equal lows detected");
   if(g_alerts.bullishFairValueGap) AddAlertMessage(messages,"Bullish FVG formed");
   if(g_alerts.bearishFairValueGap) AddAlertMessage(messages,"Bearish FVG formed");
   if(ArraySize(messages)>0)
     {
      string body="";
      for(int i=0;i<ArraySize(messages);i++) body+=(i==0 ? "" : "\n")+messages[i];
      Alert(_Symbol," ",EnumToString((ENUM_TIMEFRAMES)_Period)," - ",body);
      g_lastAlertBar=latestTime;
     }
  }

void CalculateVolatility(const int count)
  {
   ResizeCalculationArrays(count);
   g_cumulativeTR=0.0;
   g_volatilitySamples=0;
   for(int i=0;i<count;i++) CalculateVolatilityBar(i);
  }

int CalculationCapacity()
  {
   int warmup=MathMax(250,MathMax(InpSwingLength+10,InpEqualLength+10));
   int displayBars=(InpDisplayDensity==SMC_DENSITY_FULL ? MAX_CALCULATION_BARS :
                   (InpDisplayDensity==SMC_DENSITY_COMPACT ? MathMax(100,InpHistoryDisplayBars/2) :
                                                            MathMax(100,InpHistoryDisplayBars)));
   return(MathMin(MAX_CALCULATION_BARS,displayBars+warmup));
  }

void ProcessClosedBar(const int index,const bool allowDrawing,
                      ulong &structureMicros,ulong &mtfMicros)
  {
   CalculateVolatilityBar(index);
   SetTrendCandle(index,g_rates[index].open,g_rates[index].high,g_rates[index].low,g_rates[index].close);
   g_allowDrawing=allowDrawing;
   ResetAlerts();

   ulong started=GetMicrosecondCount();
   if(InpShowStrongWeak || InpShowPremiumDiscount)
      UpdateTrailingExtremes(index);
   if(InpShowFairValueGaps)
      DeleteFairValueGaps(index);

   double previousSwingHigh=g_swingHigh.currentLevel;
   double previousSwingLow=g_swingLow.currentLevel;
   double previousInternalHigh=g_internalHigh.currentLevel;
   double previousInternalLow=g_internalLow.currentLevel;

   GetCurrentStructure(MathMax(10,InpSwingLength),false,false,index);
   GetCurrentStructure(5,false,true,index);
   if(InpShowEqualHighLow)
      GetCurrentStructure(MathMax(1,InpEqualLength),true,false,index);

   if(InpShowInternals || InpShowInternalOrderBlocks || InpColorCandles)
      DisplayStructure(true,index,previousInternalHigh,previousInternalLow);
   if(InpShowStructure || InpShowSwingOrderBlocks || InpShowStrongWeak)
      DisplayStructure(false,index,previousSwingHigh,previousSwingLow);

   if(InpShowInternalOrderBlocks) DeleteOrderBlocks(true,index);
   if(InpShowSwingOrderBlocks) DeleteOrderBlocks(false,index);
   structureMicros+=GetMicrosecondCount()-started;

   started=GetMicrosecondCount();
   if(InpShowFairValueGaps) DrawFairValueGaps(index);
   mtfMicros+=GetMicrosecondCount()-started;
   g_processedClosedBars++;
  }

void DrawDynamicObjects(const int lastIndex,ulong &mtfMicros,ulong &drawingMicros)
  {
   g_allowDrawing=true;
   datetime rightTime=g_rates[lastIndex].time;

   ulong started=GetMicrosecondCount();
   if(InpShowDailyLevels && !HigherTimeframe(PERIOD_D1))
      DrawLevels("D",PERIOD_D1,InpDailyStyle,InpDailyColor,lastIndex);
   if(InpShowWeeklyLevels && !HigherTimeframe(PERIOD_W1))
      DrawLevels("W",PERIOD_W1,InpWeeklyStyle,InpWeeklyColor,lastIndex);
   if(InpShowMonthlyLevels && !HigherTimeframe(PERIOD_MN1))
      DrawLevels("M",PERIOD_MN1,InpMonthlyStyle,InpMonthlyColor,lastIndex);
   mtfMicros+=GetMicrosecondCount()-started;

   started=GetMicrosecondCount();
   if(InpShowPremiumDiscount) DrawPremiumDiscountZones(lastIndex);
   if(InpShowFairValueGaps) DrawActiveFairValueGaps();
   if(InpShowInternalOrderBlocks) DrawOrderBlocks(true,rightTime);
   if(InpShowSwingOrderBlocks) DrawOrderBlocks(false,rightTime);
   if(InpShowStrongWeak) DrawHighLowSwings(lastIndex);
   drawingMicros+=GetMicrosecondCount()-started;
  }

void LogPerformance(const string operation,const ulong dataMicros,const ulong structureMicros,
                    const ulong mtfMicros,const ulong drawingMicros)
  {
   if(!InpEnablePerformanceLog) return;
   ulong total=dataMicros+structureMicros+mtfMicros+drawingMicros;
   if(total<(ulong)MathMax(0,InpPerformanceLogThresholdMs)*1000) return;
   PrintFormat("SMC performance [%s] total=%.1f ms, data=%.1f ms, structure=%.1f ms, MTF=%.1f ms, drawing=%.1f ms, bars=%d, OB=%d/%d, FVG=%d, objects=%d",
               operation,(double)total/1000.0,(double)dataMicros/1000.0,
               (double)structureMicros/1000.0,(double)mtfMicros/1000.0,
               (double)drawingMicros/1000.0,ArraySize(g_rates),
               ArraySize(g_internalOrderBlocks),ArraySize(g_swingOrderBlocks),
               ArraySize(g_fairValueGaps),ObjectsTotal(0));
  }

void ShiftPivotIndex(Pivot &pivot)
  {
   if(pivot.barIndex>0) pivot.barIndex--;
   else pivot.barIndex=0;
  }

void DropOldestHistoryBar(const bool advanceBufferOffset=true)
  {
   int size=ArraySize(g_rates);
   if(size<=1) return;
   for(int i=1;i<size;i++)
     {
      g_rates[i-1]=g_rates[i];
      g_atr[i-1]=g_atr[i];
      g_parsedHigh[i-1]=g_parsedHigh[i];
      g_parsedLow[i-1]=g_parsedLow[i];
     }
   ArrayResize(g_rates,size-1);
   ResizeCalculationArrays(size-1);
   if(advanceBufferOffset) g_bufferOffset++;
   ShiftPivotIndex(g_swingHigh);
   ShiftPivotIndex(g_swingLow);
   ShiftPivotIndex(g_internalHigh);
   ShiftPivotIndex(g_internalLow);
   ShiftPivotIndex(g_equalHigh);
   ShiftPivotIndex(g_equalLow);
   if(g_trailing.barIndex>0) g_trailing.barIndex--;
   else g_trailing.barIndex=0;
  }

void AppendHistoryBar(const MqlRates &bar,const bool advanceBufferOffset=true)
  {
   if(ArraySize(g_rates)>=g_historyCapacity) DropOldestHistoryBar(advanceBufferOffset);
   int size=ArraySize(g_rates);
   ArrayResize(g_rates,size+1);
   ResizeCalculationArrays(size+1);
   g_rates[size]=bar;
   g_atr[size]=EMPTY_VALUE;
   g_parsedHigh[size]=bar.high;
   g_parsedLow[size]=bar.low;
  }

void BuildIncrementalState(const int count,ulong &structureMicros,
                           ulong &mtfMicros,ulong &drawingMicros)
  {
   g_prefix="SMC5_A_";
   DeleteObjectsByPrefix("SMC5_");
   ResetObjectQueues();
   ResetState();
   ResizeCalculationArrays(count);
   int renderStart=MathMax(0,count-1-EffectiveHistoryBars(count));

   // The newest bar is still open. Process it once on the next bar so stateful
   // BOS/CHoCH/FVG logic always consumes final OHLC values exactly once.
   for(int i=0;i<count-1;i++)
      ProcessClosedBar(i,i>=renderStart,structureMicros,mtfMicros);

   g_allowDrawing=true;
   int last=count-1;
   SetTrendCandle(last,g_rates[last].open,g_rates[last].high,g_rates[last].low,g_rates[last].close);
   DrawDynamicObjects(last,mtfMicros,drawingMicros);
   g_hasRendered=true;
  }

bool ApplyNewBars(const int newBars,const bool advanceBufferOffset,
                  ulong &structureMicros,ulong &mtfMicros,ulong &drawingMicros)
  {
   if(newBars<1 || newBars>=g_historyCapacity) return(false);
   MqlRates recent[];
   ArraySetAsSeries(recent,false);
   int copied=CopyRates(_Symbol,(ENUM_TIMEFRAMES)_Period,0,newBars+1,recent);
   if(copied!=newBars+1 || ArraySize(g_rates)<1) return(false);

   int last=ArraySize(g_rates)-1;
   if(recent[0].time!=g_rates[last].time) return(false);

   // Replace the former open bar with its final server value, then process it.
   g_rates[last]=recent[0];
   ProcessClosedBar(last,true,structureMicros,mtfMicros);

   for(int i=1;i<copied;i++)
     {
      AppendHistoryBar(recent[i],advanceBufferOffset);
      last=ArraySize(g_rates)-1;
      if(i<copied-1) ProcessClosedBar(last,true,structureMicros,mtfMicros);
     }

   last=ArraySize(g_rates)-1;
   SetTrendCandle(last,g_rates[last].open,g_rates[last].high,g_rates[last].low,g_rates[last].close);
   DrawDynamicObjects(last,mtfMicros,drawingMicros);
   FireAlerts(g_rates[last].time);
   return(true);
  }

void BuildIndicator(const int count)
  {
   // Double-buffer chart objects.  The old generation remains visible while
   // the new one is built, then all stale generations are removed at once.
   if(g_hasRendered)
      g_prefix=(g_prefix=="SMC5_A_" ? "SMC5_B_" : "SMC5_A_");
   else
      g_prefix="SMC5_A_";
   ResetObjectQueues();
   ResetState();
   CalculateVolatility(count);
   int renderStart=MathMax(0,count-EffectiveHistoryBars(count));

   for(int i=0;i<count;i++)
     {
      // Pine 在本根结构计算之前读取内部趋势，为当前 K 线着色。
      SetTrendCandle(i,g_rates[i].open,g_rates[i].high,g_rates[i].low,g_rates[i].close);

      // 计算仍覆盖全部历史；只跳过最终会被 Pine 的 500 对象上限淘汰的早期绘图。
      g_allowDrawing=(i>=renderStart);
      ResetAlerts();
      if(InpShowStrongWeak || InpShowPremiumDiscount)
         UpdateTrailingExtremes(i);

      if(InpShowFairValueGaps)
         DeleteFairValueGaps(i);

      double previousSwingHigh=g_swingHigh.currentLevel;
      double previousSwingLow=g_swingLow.currentLevel;
      double previousInternalHigh=g_internalHigh.currentLevel;
      double previousInternalLow=g_internalLow.currentLevel;

      GetCurrentStructure(MathMax(10,InpSwingLength),false,false,i);
      GetCurrentStructure(5,false,true,i);
      if(InpShowEqualHighLow)
         GetCurrentStructure(MathMax(1,InpEqualLength),true,false,i);

      if(InpShowInternals || InpShowInternalOrderBlocks || InpColorCandles)
         DisplayStructure(true,i,previousInternalHigh,previousInternalLow);
      if(InpShowStructure || InpShowSwingOrderBlocks || InpShowStrongWeak)
         DisplayStructure(false,i,previousSwingHigh,previousSwingLow);

      if(InpShowInternalOrderBlocks) DeleteOrderBlocks(true,i);
      if(InpShowSwingOrderBlocks) DeleteOrderBlocks(false,i);
      if(InpShowFairValueGaps) DrawFairValueGaps(i);
     }

   g_allowDrawing=true;
   int last=count-1;
   datetime rightTime=g_rates[last].time;
   // Background regions first, then active gaps and order blocks.  This keeps
   // the most actionable blocks visually above the broad premium/discount map.
   if(InpShowPremiumDiscount) DrawPremiumDiscountZones(last);
   if(InpShowFairValueGaps) DrawActiveFairValueGaps();
   if(InpShowInternalOrderBlocks) DrawOrderBlocks(true,rightTime);
   if(InpShowSwingOrderBlocks) DrawOrderBlocks(false,rightTime);

   if(InpShowDailyLevels && !HigherTimeframe(PERIOD_D1))
      DrawLevels("D",PERIOD_D1,InpDailyStyle,InpDailyColor,last);
   if(InpShowWeeklyLevels && !HigherTimeframe(PERIOD_W1))
      DrawLevels("W",PERIOD_W1,InpWeeklyStyle,InpWeeklyColor,last);
   if(InpShowMonthlyLevels && !HigherTimeframe(PERIOD_MN1))
      DrawLevels("M",PERIOD_MN1,InpMonthlyStyle,InpMonthlyColor,last);
   if(InpShowStrongWeak) DrawHighLowSwings(last);

   FireAlerts(g_rates[last].time);
   DeleteOtherIndicatorGenerations(g_prefix);
   g_hasRendered=true;
  }

int OnInit()
  {
   if(InpSwingLength<10 || InpEqualLength<1 || InpEqualThreshold<0.0 || InpEqualThreshold>0.5 ||
       InpInternalOrderBlocksCount<1 || InpInternalOrderBlocksCount>20 ||
       InpSwingOrderBlocksCount<1 || InpSwingOrderBlocksCount>20 || InpFVGExtend<0 ||
       InpGraphicsTransparency<0 || InpGraphicsTransparency>100 ||
       InpHistoryDisplayBars<100 || InpSwingStructureKeep<1 || InpInternalStructureKeep<1 ||
       InpSwingPointKeep<1 || InpEqualHighLowKeep<1 || InpFVGKeepEachSide<1)
     {
      Print("Invalid SMC input value.");
      return(INIT_PARAMETERS_INCORRECT);
     }

   SetIndexBuffer(0,g_candleOpen,INDICATOR_DATA);
   SetIndexBuffer(1,g_candleHigh,INDICATOR_DATA);
   SetIndexBuffer(2,g_candleLow,INDICATOR_DATA);
   SetIndexBuffer(3,g_candleClose,INDICATOR_DATA);
   SetIndexBuffer(4,g_candleColor,INDICATOR_COLOR_INDEX);
   ArraySetAsSeries(g_candleOpen,false);
   ArraySetAsSeries(g_candleHigh,false);
   ArraySetAsSeries(g_candleLow,false);
   ArraySetAsSeries(g_candleClose,false);
   ArraySetAsSeries(g_candleColor,false);
   PlotIndexSetDouble(0,PLOT_EMPTY_VALUE,EMPTY_VALUE);
   PlotIndexSetInteger(0,PLOT_COLOR_INDEXES,2);
   PlotIndexSetInteger(0,PLOT_LINE_COLOR,0,ThemeBullish(InpSwingBullColor));
   PlotIndexSetInteger(0,PLOT_LINE_COLOR,1,ThemeBearish(InpSwingBearColor));

   IndicatorSetString(INDICATOR_SHORTNAME,"Deltapex Ageon-Smart Money Concepts");
   IndicatorSetInteger(INDICATOR_DIGITS,_Digits);
   return(INIT_SUCCEEDED);
  }

void OnDeinit(const int reason)
  {
   DeleteAllIndicatorObjects();
   g_hasRendered=false;
   g_sourceBars=0;
   g_historyCapacity=0;
   g_processedClosedBars=0;
   ChartRedraw(0);
  }

int OnCalculate(const int rates_total,
                const int prev_calculated,
                const datetime &time[],
                const double &open[],
                const double &high[],
                const double &low[],
                const double &close[],
                const long &tick_volume[],
                const long &volume[],
                const int &spread[])
  {
   int minimum=MathMax(205,MathMax(InpSwingLength+5,InpEqualLength+5));
   if(rates_total<minimum) return(0);

   bool sourceIsSeries=ArrayGetAsSeries(time);
   int currentIndex=(sourceIsSeries ? 0 : rates_total-1);
   datetime sourceLatest=time[currentIndex];

   if(prev_calculated>0 && g_hasRendered && sourceLatest==g_lastBuiltBar)
     {
      int last=ArraySize(g_rates)-1;
      if(last>=0)
        {
         g_rates[last].time=sourceLatest;
         g_rates[last].open=open[currentIndex];
         g_rates[last].high=high[currentIndex];
         g_rates[last].low=low[currentIndex];
         g_rates[last].close=close[currentIndex];
         g_rates[last].tick_volume=tick_volume[currentIndex];
         g_rates[last].real_volume=volume[currentIndex];
         g_rates[last].spread=spread[currentIndex];
         SetTrendCandle(last,open[currentIndex],high[currentIndex],low[currentIndex],close[currentIndex]);
        }
      return(rates_total);
     }

   ulong dataMicros=0;
   ulong structureMicros=0;
   ulong mtfMicros=0;
   ulong drawingMicros=0;

   bool needsRebuild=(prev_calculated==0 || !g_hasRendered || g_sourceBars<=0 ||
                       rates_total<g_sourceBars);
   int newBars=rates_total-g_sourceBars;

   // When the terminal has reached its maximum-bars limit, a new bar replaces
   // the oldest one without increasing rates_total. Treat that as one new bar
   // instead of rebuilding the complete indicator history.
   if(!needsRebuild && newBars==0 && sourceLatest!=g_lastBuiltBar)
      newBars=1;

   if(!needsRebuild && newBars>0)
     {
      ulong started=GetMicrosecondCount();
      bool applied=ApplyNewBars(newBars,rates_total>g_sourceBars,
                                structureMicros,mtfMicros,drawingMicros);
      dataMicros=GetMicrosecondCount()-started-structureMicros-mtfMicros-drawingMicros;
      if(applied)
        {
         g_sourceBars=rates_total;
         g_lastBuiltBar=sourceLatest;
         LogPerformance("incremental",dataMicros,structureMicros,mtfMicros,drawingMicros);
         return(rates_total);
        }
      needsRebuild=true;
     }

   ulong started=GetMicrosecondCount();
   ArraySetAsSeries(g_rates,false);
   int requested=EffectiveCalculationBars(rates_total);
   int copied=CopyRates(_Symbol,(ENUM_TIMEFRAMES)_Period,0,requested,g_rates);
   dataMicros=GetMicrosecondCount()-started;
   if(copied<minimum) return(prev_calculated);

   g_bufferOffset=rates_total-copied;
   g_sourceBars=rates_total;
   g_historyCapacity=CalculationCapacity();
   for(int i=0;i<rates_total;i++)
     {
      g_candleOpen[i]=EMPTY_VALUE;
      g_candleHigh[i]=EMPTY_VALUE;
      g_candleLow[i]=EMPTY_VALUE;
      g_candleClose[i]=EMPTY_VALUE;
      g_candleColor[i]=EMPTY_VALUE;
     }
   BuildIncrementalState(copied,structureMicros,mtfMicros,drawingMicros);
   g_lastBuiltBar=g_rates[copied-1].time;
   LogPerformance("initial/rebuild",dataMicros,structureMicros,mtfMicros,drawingMicros);
   return(rates_total);
  }
//+------------------------------------------------------------------+
