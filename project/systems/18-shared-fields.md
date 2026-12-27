# 18: shared open fields

On top of 17. odyssues, 24 Dec 13:04: "field should completely joined and owned in groups as they would be naturally".

- `Frame.Commons` is an array of `OpenField(Id, Place, At, Facing, Edge, Strips)`; `Strip(Family, From, To, State)`. From and To are metres across the furrows from At, along (-sin Facing, cos Facing). Family is -1 when nobody holds it. State: 0 stubble, 1 ploughed, 2 growing, 3 ripe, 4 left to grass.
- Edge goes round the field in order and may be hollow in places: fill strip by strip. Edge and Strips are the same arrays until something in them changes. Place is -1 when nobody holds any of it.
- `Frame.Fields` is still filled, one entry of four corners per strip.

## Why they form
- Ploughing goes 12% quicker for each other family sharing the team, up to five more, so people take a strip where others plough already.
- Whoever needs land takes the next strip or one somebody let go, so a family's strips lie mixed with the others'.
- Cropping wears the ground out, grass brings it back, so each family rests its tired strips unless its larder is low.
- New fields are begun against the side or end of one that is there, and furrows run on to meet the next field. They stop at water, stone, walls, houses and well-worn ways.
- A family farms at least for its own bread, whatever the market pays.

Checked: 23 Realm tests, godot builds, three lands for 14 years (414 to 468 people, hunger 0.01). Not run: the older suite on 18 (nothing outside Realm changed). Not yet seen in Godot.
