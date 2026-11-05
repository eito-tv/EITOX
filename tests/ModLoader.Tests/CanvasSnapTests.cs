using ModLoader.Services;

namespace ModLoader.Tests;

public class CanvasSnapTests
{
    [Fact]
    public void Guides_are_edges_thirds_and_centre()
    {
        Assert.Equal([0, 256 / 3.0, 128, 512 / 3.0, 256], CanvasSnap.Guides(256));
    }

    [Fact]
    public void Span_centre_near_the_middle_snaps_to_it()
    {
        // 100 px wide starting at 75 → centre at 125, 3 px from the middle guide.
        var (start, guide) = CanvasSnap.SnapSpan(75, 100, 256);
        Assert.Equal(78, start, 6);
        Assert.Equal(128, guide);
    }

    [Fact]
    public void Span_edge_near_the_canvas_edge_snaps_to_it()
    {
        var (start, guide) = CanvasSnap.SnapSpan(-4, 50, 256);
        Assert.Equal(0, start, 6);
        Assert.Equal(0.0, guide);

        (start, guide) = CanvasSnap.SnapSpan(210, 50, 256); // right edge at 260
        Assert.Equal(206, start, 6);
        Assert.Equal(256.0, guide);
    }

    [Fact]
    public void Span_far_from_every_guide_is_left_alone()
    {
        var (start, guide) = CanvasSnap.SnapSpan(20, 40, 256); // edges 20/60, centre 40
        Assert.Equal(20, start);
        Assert.Null(guide);
    }

    [Fact]
    public void Span_takes_the_closest_guide()
    {
        // Left edge 5 px from 0, centre 1 px from the first third (85.33): the third wins.
        var (start, guide) = CanvasSnap.SnapSpan(5, 160.67, 256);
        Assert.Equal(256 / 3.0, guide);
        Assert.Equal(256 / 3.0, start + (160.67 / 2), 6);
    }

    [Fact]
    public void Edge_snaps_to_a_nearby_guide_but_never_to_the_anchor()
    {
        Assert.Equal((256.0, 4.0), CanvasSnap.SnapEdge(252, 0, 256));
        Assert.Null(CanvasSnap.SnapEdge(3, 0, 256)); // the only close guide is the anchor itself
        Assert.Null(CanvasSnap.SnapEdge(40, 0, 256));
    }
}
