// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>End-to-end tests of <see cref="SessionDetection"/> against the real embedded catalog — spec 9.6/9.7 wired together over a whole session's movements (mini-fase G4).</summary>
public class SessionDetectionTests
{
    private readonly CatalogDocument _catalog = new CatalogService().Document;

    private static Movement Charge(DateOnly date, string concept, decimal amount) => new(date, concept, -amount);

    [Fact]
    public void Detect_FindsARegularMonthlySubscription_AndTagsItWithTheCatalogId()
    {
        var movements = new List<Movement>
        {
            Charge(new DateOnly(2025, 11, 5), "NETFLIX.COM", 12.99m),
            Charge(new DateOnly(2025, 12, 5), "NETFLIX.COM", 12.99m),
            Charge(new DateOnly(2026, 1, 5), "NETFLIX.COM", 12.99m),
            Charge(new DateOnly(2026, 2, 5), "NETFLIX.COM", 12.99m),
        };

        var result = SessionDetection.Detect(movements, _catalog);

        var detection = Assert.Single(result.Detections);
        Assert.Equal("netflix", detection.CatalogId);
        Assert.Equal("Netflix", detection.Name);
        Assert.Equal(RecurrenceConfidence.High, detection.Confidence);
        Assert.Empty(result.Discarded);
    }

    [Fact]
    public void Detect_ProposesASingleAnnualCharge_WhenTheCatalogItemHasItsOwnBankPattern()
    {
        var movements = new List<Movement> { Charge(new DateOnly(2026, 3, 1), "AMAZON PRIME MEMBRESIA", 49.90m) };

        var result = SessionDetection.Detect(movements, _catalog);

        var detection = Assert.Single(result.Detections);
        Assert.Equal("amazon-prime", detection.CatalogId);
        Assert.Equal(RecurrenceConfidence.Medium, detection.Confidence);
    }

    [Fact]
    public void Detect_PutsErraticChargesInTheDiscardedBucket_NotInDetections()
    {
        var movements = new List<Movement>
        {
            Charge(new DateOnly(2025, 9, 2), "BAR LA ESQUINA", 8.00m),
            Charge(new DateOnly(2025, 10, 19), "BAR LA ESQUINA", 35.00m),
            Charge(new DateOnly(2025, 12, 3), "BAR LA ESQUINA", 3.00m),
            Charge(new DateOnly(2026, 1, 28), "BAR LA ESQUINA", 60.00m),
        };

        var result = SessionDetection.Detect(movements, _catalog);

        Assert.Empty(result.Detections);
        var discarded = Assert.Single(result.Discarded);
        Assert.Equal(RecurrenceConfidence.NotLikelyFixed, discarded.Confidence);
    }

    [Fact]
    public void Detect_DeduplicatesIdenticalMovements_AcrossWhatWouldBeTwoFiles()
    {
        var sameCharge = Charge(new DateOnly(2026, 2, 5), "NETFLIX.COM", 12.99m);

        // As if the same statement period had been uploaded twice, in two different files.
        var result = SessionDetection.Detect([sameCharge, sameCharge], _catalog);

        Assert.Empty(result.Detections); // a single real charge — not enough evidence for a proposal
        Assert.Empty(result.Discarded);
    }

    [Fact]
    public void Detect_MergesARenamedConcept_IntoOneHighConfidenceDetection()
    {
        // The bank changed the statement's wording for the same Netflix subscription mid-period.
        var movements = new List<Movement>
        {
            Charge(new DateOnly(2025, 11, 5), "NETFLIX.COM", 12.99m),
            Charge(new DateOnly(2025, 12, 5), "NETFLIX.COM", 12.99m),
            Charge(new DateOnly(2026, 1, 5), "NETFLIX SUSCRIPCION", 12.99m),
            Charge(new DateOnly(2026, 2, 5), "NETFLIX SUSCRIPCION", 12.99m),
        };

        var result = SessionDetection.Detect(movements, _catalog);

        var detection = Assert.Single(result.Detections);
        Assert.Equal("netflix", detection.CatalogId);
        Assert.Equal(4, detection.Movements.Count);
        Assert.Equal(RecurrenceConfidence.High, detection.Confidence);
    }

    [Fact]
    public void Detect_SuggestsAnnualItems_NotYetDetected_OverAShortPeriod()
    {
        var movements = new List<Movement>
        {
            Charge(new DateOnly(2026, 1, 5), "NETFLIX.COM", 12.99m),
            Charge(new DateOnly(2026, 6, 5), "NETFLIX.COM", 12.99m),
        };

        var result = SessionDetection.Detect(movements, _catalog);

        Assert.Equal(6, result.AnnualSuggestions.CoveredMonths);
        Assert.Contains(result.AnnualSuggestions.Items, item => item.Id == "ibi");
        Assert.Contains(result.AnnualSuggestions.Items, item => item.Id == "amazon-prime");
    }

    [Fact]
    public void Detect_ExcludesAnAlreadyDetectedAnnualItem_FromSuggestions()
    {
        var movements = new List<Movement>
        {
            Charge(new DateOnly(2026, 1, 1), "AMAZON PRIME MEMBRESIA", 49.90m),
            Charge(new DateOnly(2026, 3, 5), "NETFLIX.COM", 12.99m),
        };

        var result = SessionDetection.Detect(movements, _catalog);

        Assert.Contains(result.Detections, d => d.CatalogId == "amazon-prime");
        Assert.DoesNotContain(result.AnnualSuggestions.Items, item => item.Id == "amazon-prime");
    }

    [Fact]
    public void Detect_LimitsTheDiscardedBucketToTen_OrderedByChargeCountDescending()
    {
        var movements = new List<Movement>();

        for (var merchant = 0; merchant < 12; merchant++)
        {
            var chargeCount = merchant + 3; // each merchant gets a different, increasing number of erratic charges

            for (var i = 0; i < chargeCount; i++)
            {
                // 45-day gaps: never two charges in the same calendar month (so SeriesSplitting
                // never fragments a merchant's own charges into several 1-charge series), and
                // outside every spec 9.6 bucket (27-33 days, 55-66...), so the interval is
                // always null and the result is always "probablemente no son gastos fijos".
                movements.Add(Charge(new DateOnly(2020, 1, 1).AddDays(merchant * 700 + i * 45), $"COMERCIO {merchant}", 3.00m + i * 7.37m));
            }
        }

        var result = SessionDetection.Detect(movements, _catalog);

        Assert.Equal(10, result.Discarded.Count);
        Assert.Equal(result.Discarded.OrderByDescending(d => d.Movements.Count).Select(d => d.Movements.Count), result.Discarded.Select(d => d.Movements.Count));
    }
}
