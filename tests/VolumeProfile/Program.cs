using ATAS.Indicators.Technical;

static void Check(bool result, string message)
{
	if (!result) throw new InvalidOperationException(message);
}

var range = new ProfileRange(0m, 100m);
var accumulator = new SwingVolumeProfile();
accumulator.Add(0m, 1m);
accumulator.Add(5m, 3m);
accumulator.Add(47.5m, 4m);
accumulator.Add(52.5m, 5m);
accumulator.Add(95m, 6m);
accumulator.Add(100m, 7m);
accumulator.Add(100.25m, 500m);
accumulator.Add(50m, -1m);
accumulator.Add(40m, 2m);
accumulator.Add(40m, 6m);
accumulator.Add(97.5m, 4m);
accumulator.Add(99.75m, 4m);
var snapshot = accumulator.Build(range, 0.25m, 40);
var dense = accumulator.Build(range, 0.25m, SwingVolumeProfile.MaximumRows);

Check(snapshot.Rows.Sum(row => row.Volume) == 42m && dense.Rows.Sum(row => row.Volume) == 42m,
	"Each in-range level must appear in exactly one row at any resolution.");
Check(snapshot.Rows.Length <= 40 && dense.Rows.Length <= SwingVolumeProfile.MaximumRows
	&& snapshot.Rows.Length < dense.Rows.Length, "The row limit must control histogram density.");
Check(snapshot.Rows[0].Low == range.Low && snapshot.Rows[^1].High == range.High
	&& snapshot.Rows.Skip(1).Zip(snapshot.Rows, (next, previous) => next.Low == previous.High).All(x => x),
	"Tick groups must cover the entire Swing range without gaps.");
Check(snapshot.Rows.Skip(1).SkipLast(1).All(row => row.High - row.Low == 2.75m),
	"Interior rows must group a whole number of ticks.");
Check(snapshot.Poc == 40m && snapshot.MaxRowVolume == 11m,
	"POC must use exact cumulative price level, not the highest-volume row.");
Check(dense.Poc == snapshot.Poc, "Changing the row limit must not move the POC.");

accumulator.MarkMissingPriceLevels();
Check(accumulator.Build(range, 0.25m, 40).MissingPriceLevels && !snapshot.MissingPriceLevels,
	"Coverage changes must not mutate a published snapshot.");
accumulator.Clear();
Check(accumulator.Build(range, 0.25m, 40) is { Poc: null, MissingPriceLevels: false },
	"Moving the anchor must discard all old data and missing-data flags.");

range = new ProfileRange(-10m, 10m);
accumulator.Add(-8m, 12m);
accumulator.Add(1.25m, 12m);
accumulator.Add(-1.25m, 12m);
Check(accumulator.Build(range, 0.25m, 160).Poc == -1.25m,
	"Ties must favor the closest price to midpoint, then the lower price.");

accumulator.Clear();
accumulator.Add(-0.25m, 4m);
accumulator.Add(0m, 5m);
accumulator.Add(0.25m, 6m);
var singleTick = accumulator.Build(new ProfileRange(-0.25m, 0.25m), 0.25m, 160);
Check(singleTick.Rows.Length == 3 && singleTick.Rows.Select(row => row.Volume).SequenceEqual(new[] { 4m, 5m, 6m })
	&& singleTick.Rows[1].Low == -0.125m && singleTick.Rows[1].High == 0.125m,
	"Narrow ranges must show one stripe per traded price, centered between the neighboring ticks.");

var noTickSize = accumulator.Build(new ProfileRange(-0.25m, 0.25m), 0m, 160);
Check(noTickSize.Rows.Length == 160 && noTickSize.Poc == singleTick.Poc && noTickSize.Rows.Sum(row => row.Volume) == 15m,
	"Missing TickSize must preserve the distribution and exact POC.");
Console.WriteLine("Volume profile checks passed.");
