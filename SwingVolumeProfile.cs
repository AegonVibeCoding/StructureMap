namespace ATAS.Indicators.Technical;

using System;
using System.Collections.Generic;

internal enum ProfileBand { Discount, Neutral, Equilibrium, Premium }

internal readonly record struct ProfileRange(decimal Low, decimal High)
{
	public decimal DiscountTop => 0.95m * Low + 0.05m * High;
	public decimal EquilibriumBottom => 0.525m * Low + 0.475m * High;
	public decimal EquilibriumTop => 0.475m * Low + 0.525m * High;
	public decimal PremiumBottom => 0.05m * Low + 0.95m * High;

	public ProfileBand GetBand(decimal price)
	{
		if (price >= PremiumBottom) return ProfileBand.Premium;
		if (price <= DiscountTop) return ProfileBand.Discount;
		return price >= EquilibriumBottom && price <= EquilibriumTop
			? ProfileBand.Equilibrium : ProfileBand.Neutral;
	}
}

internal readonly record struct ProfileRow(decimal Low, decimal High, decimal Volume, ProfileBand Band);
internal sealed record ProfileSnapshot(ProfileRange Range, ProfileRow[] Rows, decimal MaxRowVolume,
	decimal? Poc, bool MissingPriceLevels);

internal sealed class SwingVolumeProfile
{
	public const int MinimumRows = 20;
	public const int MaximumRows = 240;

	private readonly Dictionary<decimal, decimal> _volumeByPrice = new();
	private bool _missingPriceLevels;

	public void Clear()
	{
		_volumeByPrice.Clear();
		_missingPriceLevels = false;
	}

	public void Add(decimal price, decimal volume)
	{
		if (volume <= 0)
			return;

		_volumeByPrice.TryGetValue(price, out var accumulatedVolume);
		_volumeByPrice[price] = accumulatedVolume + volume;
	}

	public void MarkMissingPriceLevels() => _missingPriceLevels = true;

	public ProfileSnapshot Build(ProfileRange range, decimal tickSize, int rowLimit)
	{
		if (range.High <= range.Low)
			return new ProfileSnapshot(range, [], 0, null, _missingPriceLevels);

		var rows = CreateRows(range, tickSize, Math.Clamp(rowLimit, MinimumRows, MaximumRows));
		var midpoint = range.Low + (range.High - range.Low) / 2;
		decimal? poc = null;
		var pocVolume = 0m;
		var maxRowVolume = 0m;
		foreach (var (price, volume) in _volumeByPrice)
		{
			if (price < range.Low || price > range.High)
				continue;

			if (!poc.HasValue || volume > pocVolume
				|| (volume == pocVolume && PreferPrice(price, poc.Value, midpoint)))
			{
				poc = price;
				pocVolume = volume;
			}

			var index = FindRow(rows, price);
			var row = rows[index];
			row = row with { Volume = row.Volume + volume };
			rows[index] = row;
			maxRowVolume = Math.Max(maxRowVolume, row.Volume);
		}

		return new ProfileSnapshot(range, rows, maxRowVolume, poc, _missingPriceLevels);
	}

	private static ProfileRow[] CreateRows(ProfileRange range, decimal tickSize, int rowLimit)
	{
		var firstEdge = range.Low;
		var step = (range.High - range.Low) / rowLimit;
		var count = rowLimit;
		if (tickSize > 0)
		{
			var firstTick = decimal.Ceiling(range.Low / tickSize);
			var lastTick = decimal.Floor(range.High / tickSize);
			var ticks = lastTick - firstTick + 1;
			if (ticks > 0)
			{
				var ticksPerRow = decimal.Ceiling(ticks / rowLimit);
				count = (int)decimal.Ceiling(ticks / ticksPerRow);
				step = ticksPerRow * tickSize;
				// At single-tick resolution each traded price sits in the middle of its stripe.
				firstEdge = firstTick * tickSize - tickSize / 2;
			}
		}

		var rows = new ProfileRow[count];
		var low = range.Low;
		for (var i = 0; i < rows.Length; i++)
		{
			var high = i == rows.Length - 1 ? range.High : firstEdge + step * (i + 1);
			var center = low + (high - low) / 2;
			rows[i] = new ProfileRow(low, high, 0, range.GetBand(center));
			low = high;
		}
		return rows;
	}

	// Rows share edges. Each lower edge is inclusive; only the final upper edge is inclusive.
	private static int FindRow(ProfileRow[] rows, decimal price)
	{
		var low = 0;
		var high = rows.Length - 1;
		while (low < high)
		{
			var middle = (low + high) / 2;
			if (price < rows[middle].High)
				high = middle;
			else
				low = middle + 1;
		}

		return low;
	}

	private static bool PreferPrice(decimal candidate, decimal current, decimal midpoint)
	{
		var candidateDistance = Math.Abs(candidate - midpoint);
		var currentDistance = Math.Abs(current - midpoint);
		return candidateDistance < currentDistance || (candidateDistance == currentDistance && candidate < current);
	}
}
