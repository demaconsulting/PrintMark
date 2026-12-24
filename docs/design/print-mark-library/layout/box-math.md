### BoxMath

![Layout Structure](LayoutView.svg)

The BoxMath unit does the arithmetic of page layers: where a box lies on a page and how a picture fills its box. Its
source file is `Layout/BoxMath.cs`.

#### Purpose

Layers (color bands, logos, text boxes, watermarks) are described in the theme with distances from edges, shares of the
page, anchors, and sizes that may be missing. Turning those descriptions into rectangles is separate from painting them
so that the rules can be stated and tested without pages, fonts, or documents. All members are pure functions.

#### Data Model

The unit is a static class without state. It consumes the box kinds of the page template (`EdgeBox`: distances from the
left, right, top, and bottom and a width and height, any two of the three on each axis; and `AnchorBox`: a point of the
reference, offsets that move inward, and an optional size), the reference of a box (the page or the content frame),
`Length` values (points, millimeters, centimeters, inches, or a percentage), the `ImageFit` of a picture (cover,
contain, or stretch), and the `Area` of the page layout for rectangles.

#### Key Methods

##### BoxMath.Resolve(box, page, content, autoWidth, autoHeight, fontSize)

Resolves a box to a rectangle in points from the top-left corner of the page. The reference rectangle is the page or the
content frame as the box says. A length in `em` is a multiple of `fontSize`, which the caller gives (the painter passes
the size of the body text of the theme in force; the default is 11 points, `DefaultFontSize`, for callers that give
none). Offsets move inward from the edge or anchor they refer to, so a negative distance from an edge, or a negative
offset from an anchor, counts as zero and the box never lies outside its reference. For an edge box each axis is
resolved on its own: a percentage is a part of the extent of the reference along that axis; when the start and the end
distance are given, the size is what lies between them; when only one distance is given, the size is the given size,
else the automatic size, else what is left of the reference from that distance; when no distance is given, the box
starts at the beginning of the reference and has the given size, else the automatic size, else the whole extent. The
automatic size is what the caller passes (the height of text, or the width of a rotated text), null for none. For an
anchor box the size is the given size, else the automatic size, else the extent of the reference; the anchor names the
horizontal and vertical side (left, center, or right and top, middle, or bottom), and the offsets always move inward:
the box moves right and down from a left or top anchor, left and up from a right or bottom anchor, and from the center
it is centered and shifted right and down by the offsets. A box that is not an edge or anchor box is the reference
itself. The height of an edge box or an anchor box is then bounded by `MinHeight` and `MaxHeight` of the box (lengths; a
percentage is of the height of the reference), the greatest winning when they disagree; a box that is fixed at its
bottom keeps its bottom, so its top moves. An edge box with `FitHeight` (`height: auto` with both a top and a bottom)
takes the automatic height at its bottom edge, at most the space between the edges. Postcondition: no size is negative;
a distance that leaves no room gives size 0.

##### BoxMath.AutoHeightLimit(box, page, content, fontSize)

Gives the greatest height of a box that takes the height of its content (a signatories layer without a height), in
points and never negative. A box with `FitHeight` is limited by the space between its edges. Otherwise the limit is, for
an edge box with a bottom and no top, the distance from the top of the content frame to the bottom of the box (the box
grows up from its bottom, which is not moved); for any other edge box the distance from its top (0 when it has none) to
the bottom of the content frame; for an anchored box the same from a top anchor, from a bottom anchor, and the height of
the frame for a center anchor. A box that is below the bottom of the frame, or above its top, has no room and the limit
is 0. An explicit `MaxHeight` replaces the content frame as the limit (it never exceeds the space between the edges of a
box with `FitHeight`).

##### BoxMath.FitImage(box, imageWidth, imageHeight, fit, focusX, focusY)

Computes the rectangle that the whole picture is drawn in, in its box. Stretch (and an image of no size) gives the box
itself. Cover scales the picture by the larger of the two ratios of box to image so that it covers the box, contain by
the smaller so that all of it is visible, keeping the proportions. The free room (negative for cover, so the picture is
larger than the box) is shared by the focus: the picture is placed at the box edge plus the free room times the focus,
where a focus of 0 is the left or top and 1 the right or bottom, limited to that range; 0.5 centers the picture. The
caller clips a cover picture to the box. Preconditions: the image size is positive (otherwise the box is returned).

#### Error Handling

N/A - the functions are total: any box and any sizes give a rectangle, a missing size has a rule, and a negative size or
a negative offset is clamped to zero, so that a theme with an impossible box draws nothing at that place (or stays on
the page) instead of failing.

#### Dependencies

- **PageTemplate** (Theming): the box kinds, references, anchors, and image fits.
- **Theme** (Theming): `Length` and its units.
- **PageLayout**: the `Area` rectangle.

#### Callers

`PageLayerPainter`, which resolves the box of every layer, asks for the limit of the box of a signatories layer, and
fits the pictures of image layers.
