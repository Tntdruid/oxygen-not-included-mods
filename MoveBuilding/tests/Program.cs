using System;
using MoveBuilding;

int failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }

var machine = new Traits { Buildable = true, Freestanding = true };
Verdict With(Func<Traits, Traits> change) => Rules.Judge(change(machine));
Check("a machine can be moved", Rules.Judge(machine) == Verdict.Yes);
Check("what the player cannot build stays", With(t => { t.Buildable = false; return t; }) == Verdict.Never);
Check("pipes, wires and walls stay", With(t => { t.Freestanding = false; return t; }) == Verdict.Never);
Check("tiles, doors and rocket parts stay", With(t => { t.Anchored = true; return t; }) == Verdict.Never);
Check("a planter with a plant says why", With(t => { t.HasPlant = true; return t; }) == Verdict.Plant);
Check("so does a building with a duplicant inside", With(t => { t.HasPassenger = true; return t; }) == Verdict.Passenger);
Check("no reason is given for what can never move", With(t => { t.Anchored = t.HasPlant = true; return t; }) == Verdict.Never);

Check("it keeps what it was built of", string.Join(",", Rules.Materials(new[] { "Steel", "Plastic" }, new[] { "Iron", "Glass" })) == "Steel,Plastic");
Check("a part without a known material gets the usual one", string.Join(",", Rules.Materials(new[] { "Steel" }, new[] { "Iron", "Glass" })) == "Steel,Glass");
Check("parts it no longer has are left out", string.Join(",", Rules.Materials(new[] { "Steel", "Plastic" }, new[] { "Iron" })) == "Steel");
Check("nothing known at all", string.Join(",", Rules.Materials(null, new[] { "Iron" })) == "Iron");

Check("each storage goes to the same one", Rules.StorageFor(0, 2) == 0 && Rules.StorageFor(1, 2) == 1);
Check("nothing is lost when there are fewer", Rules.StorageFor(2, 2) == 1 && Rules.StorageFor(0, 0) == -1);

Console.WriteLine(failed == 0 ? "All tests passed" : failed + " failed");
return failed == 0 ? 0 : 1;
