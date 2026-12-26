using System.Collections.Generic;
using UnityEngine;

namespace US13.Shuttles
{
	/// <summary>
	/// Reusable 2D visibility graph. All coordinates refer to the shuttle's steering pivot.
	/// </summary>
	public sealed class ShuttleRoutePlanner
	{
		private const float CornerMargin = 0.125f;
		private const float TileEdgeTolerance = 0.001f;

		private readonly List<Rect>                          obstacles       = new();
		private readonly List<Rect>                          cornerBounds    = new();
		private readonly List<(Rect Bounds, Vector2 Travel)> traffic         = new();
		private readonly List<Vector2>                       route           = new();
		private readonly List<Vector2>                       cardinalRoute   = new(3);
		private          Vector2                             cardinalGoal;
		private readonly List<Node>                          nodes           = new();
		private readonly List<Rect>                          failedObstacles = new();
		private          Vector2                             failedStart;
		private          Vector2                             failedGoal;
		private          Vector2?                            dockApproach;
		private          bool                                enteringDock;
		private          Rect?                               lastBlocker;

		// Reverse order, with the goal first and the active waypoint last.
		internal IReadOnlyList<Vector2> RemainingRoute => route;
		internal Vector2? CardinalWaypoint => cardinalRoute.Count > 0 ? cardinalRoute[0] : null;

		private struct Node
		{
			public Vector2 Position;
			public float   Cost;
			public float   Remaining;
			public float   Estimate;
			public int     Parent;
			public bool    Closed;
		}

		public void BeginFrame()
		{
			lastBlocker = null;
			obstacles.Clear();
			cornerBounds.Clear();
			traffic.Clear();
			dockApproach = null;
			enteringDock = false;
		}

		// Join consecutive cells into runs, then extend identical runs up the next row.
		// The input is a private snapshot, so it can be sorted in place.
		public static List<Rect> MergeTiles(List<Vector2Int> cells)
		{
			cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
			var rectangles = new List<Rect>();
			var lastRun = new Dictionary<(int, int), int>();
			for (int i = 0; i < cells.Count;)
			{
				Vector2Int first = cells[i++];
				int end = first.x + 1;
				while (i < cells.Count && cells[i].y == first.y && cells[i].x == end)
				{
					end++;
					i++;
				}

				var run = (first.x, end);
				if (lastRun.TryGetValue(run, out int index) && rectangles[index].yMax == first.y - 0.5f)
				{
					Rect rect = rectangles[index];
					rect.yMax = first.y + 0.5f;
					rectangles[index] = rect;
				}
				else
				{
					lastRun[run] = rectangles.Count;
					rectangles.Add(new Rect(first.x - 0.5f, first.y - 0.5f, end - first.x, 1));
				}
			}

			return rectangles;
		}

		internal static bool CrossesBounds(Vector2 start, Vector2 goal, Vector2 min, Vector2 max)
		{
			return Intersects(Rect.MinMaxRect(min.x, min.y, max.x, max.y), start, goal - start);
		}

		// Transform the complete tile edges, including the half-tile on each side.
		public static Rect WorldTileRect(Rect local, Matrix4x4 transform)
		{
			Vector2 center = transform.MultiplyPoint3x4(local.center);
			Vector2 size = new Vector2(Mathf.Abs(transform.m00) * local.width + Mathf.Abs(transform.m01) * local.height,
			                           Mathf.Abs(transform.m10) * local.width + Mathf.Abs(transform.m11) * local.height);
			// Allow flush tile edges in exact-width passages despite transform rounding.
			Vector2 half = size * 0.5f - Vector2.one * TileEdgeTolerance;
			return new Rect(center - half, half * 2);
		}

		// The first inbound buoy can be inside the host's expanded bounds.
		// Keep routing around the host until we're on the short segment from
		// its nearest edge to the buoy. Only then may the caller omit the host.
		public bool CanEnterDock(Vector2 start, Vector2 goal, Vector2 min, Vector2 max)
		{
			if (!TryDockExit(goal, min, max, out Vector2 approach))
			{
				return false;
			}

			Vector2 closest = Vector2.Max(Vector2.Min(approach, goal),
			                              Vector2.Min(Vector2.Max(approach, goal), start));
			enteringDock = (start - closest).sqrMagnitude <= 0.0001f;
			dockApproach = approach;
			return enteringDock;
		}

		// A mapped outbound buoy can still be inside the docking station's
		// bounding box. Clear its nearest edge before routing to the next station.
		public static bool TryDockExit(Vector2 pivot, Vector2 min, Vector2 max, out Vector2 exit)
		{
			exit = pivot;
			if (pivot.x < min.x || pivot.x > max.x || pivot.y < min.y || pivot.y > max.y)
			{
				return false;
			}

			Vector2 low  = pivot - min;
			Vector2 high = max - pivot;
			if (Mathf.Min(low.x, high.x) <= Mathf.Min(low.y, high.y))
			{
				exit.x = low.x <= high.x ? min.x - CornerMargin : max.x + CornerMargin;
			}
			else
			{
				exit.y = low.y <= high.y ? min.y - CornerMargin : max.y + CornerMargin;
			}

			return true;
		}

		// Subtract the entire footprint, including asymmetric offsets from a docking connector.
		// Sweeping the obstacle forward reserves space for crossing traffic during this step.
		public void AddObstacle(Vector2 min, Vector2 max, Vector2 hullMin, Vector2 hullMax, Vector2 travel)
		{
			AddObstacle(min, max, hullMin, hullMax, travel, CornerMargin);
		}

		public void AddTileObstacle(Rect world, Vector2 hullMin, Vector2 hullMax, Vector2 travel)
		{
			AddObstacle(world.min, world.max, hullMin, hullMax, travel, TileEdgeTolerance);
		}

		private void AddObstacle(Vector2 min, Vector2 max, Vector2 hullMin, Vector2 hullMax, Vector2 travel, float margin)
		{
			min -= hullMax;
			max -= hullMin;
			traffic.Add((Rect.MinMaxRect(min.x, min.y, max.x, max.y), travel));
			min += Vector2.Min(travel, Vector2.zero);
			max += Vector2.Max(travel, Vector2.zero);
			obstacles.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
			cornerBounds.Add(Rect.MinMaxRect(min.x - margin, min.y - margin, max.x + margin, max.y + margin));
		}

		private static bool Clip(float start, float delta, float min, float max, ref float enter, ref float exit)
		{
			if (delta == 0)
			{
				return start >= min && start <= max;
			}

			float a = (min - start) / delta;
			float b = (max - start) / delta;
			enter = Mathf.Max(enter, Mathf.Min(a, b));
			exit  = Mathf.Min(exit, Mathf.Max(a, b));
			return enter <= exit;
		}

		private static bool Intersects(Rect box, Vector2 from, Vector2 delta)
		{
			float enter = 0, exit = 1;
			return Clip(from.x, delta.x, box.xMin, box.xMax, ref enter, ref exit) &&
			       Clip(from.y, delta.y, box.yMin, box.yMax, ref enter, ref exit);
		}

		// Closed intervals reject tangencies, collinear edges and segments entirely inside a box.
		public bool IsClear(Vector2 from, Vector2 to)
		{
			if (obstacles.Count == 0) return true;
			Vector2 delta = to - from;
			// Consecutive visibility checks often fan out from the same corner.
			// Recheck the last obstruction first. The obstacle set only grows until BeginFrame.
			if (lastBlocker.HasValue && Intersects(lastBlocker.Value, from, delta)) return false;

			// Leave a rounding margin at the endpoints. Clip remains authoritative
			// for tangencies and near-contact with moving obstacles.
			Vector2 min = Vector2.Min(from, to) - Vector2.one * TileEdgeTolerance;
			Vector2 max = Vector2.Max(from, to) + Vector2.one * TileEdgeTolerance;
			foreach (Rect box in obstacles)
			{
				if (box.yMin > max.y || box.yMax < min.y || box.xMin > max.x || box.xMax < min.x) continue;
				if (!Intersects(box, from, delta)) continue;
				lastBlocker = box;
				return false;
			}

			return true;
		}

		public Vector2 CardinalStep(Vector2 start, Vector2 target, float distance)
		{
			if (distance <= 0) return Vector2.zero;
			// Keep a separate route: the visibility graph can skip a corner every
			// frame as diagonal shortcuts open, even when our straight leg is clear.
			if ((cardinalGoal - target).sqrMagnitude > 0.0001f) cardinalRoute.Clear();
			while (cardinalRoute.Count > 0 && (cardinalRoute[0] - start).sqrMagnitude < 0.000001f)
			{
				cardinalRoute.RemoveAt(0);
			}

			Vector2 from = start;
			for (int i = 0; i < cardinalRoute.Count; i++)
			{
				Vector2 to = cardinalRoute[i];
				if ((Mathf.Abs(to.x - from.x) > TileEdgeTolerance && Mathf.Abs(to.y - from.y) > TileEdgeTolerance) ||
				    !IsClear(from, to))
				{
					cardinalRoute.Clear();
					break;
				}
				from = to;
			}

			if (cardinalRoute.Count == 0)
			{
				cardinalGoal = target;
				bool followsRoute = route.Count > 1 && route[0].Equals(target);
				bool planned = PlanCardinalLegs(start, target, followsRoute);
				// Skip as many diagonal graph corners as a clear cardinal route allows.
				for (int i = 1; !planned && followsRoute && i < route.Count; i++)
				{
					planned = PlanCardinalLegs(start, route[i], false);
				}
				if (!planned)
				{
					// In a winding passage, advance to the next visible corner or a
					// reachable part of its segment, rather than alternating per tick.
					Vector2 next = followsRoute ? route[route.Count - 1] : target;
					if (!IsClear(start, next)) return Vector2.zero;
					while (!PlanCardinalLegs(start, next, false))
					{
						Vector2 midpoint = (start + next) * 0.5f;
						if (midpoint == next || midpoint == start) return Vector2.zero;
						next = midpoint;
					}
				}
			}

			Vector2 delta = cardinalRoute[0] - start;
			if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)) delta.y = 0;
			else delta.x = 0;
			Vector2 step = Vector2.ClampMagnitude(delta, distance);
			return IsClear(start, start + step) ? step : Vector2.zero;
		}

		private bool PlanCardinalLegs(Vector2 start, Vector2 goal, bool followsRoute)
		{
			Vector2 delta = goal - start;
			if ((Mathf.Abs(delta.x) < TileEdgeTolerance || Mathf.Abs(delta.y) < TileEdgeTolerance) &&
			    IsClear(start, goal))
			{
				cardinalRoute.Add(goal);
				return true;
			}

			// Prefer one turn. Try the longer straight run first.
			bool horizontal = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y);
			for (int i = 0; i < 2; i++, horizontal = !horizontal)
			{
				Vector2 bend = horizontal ? new Vector2(goal.x, start.y) : new Vector2(start.x, goal.y);
				if (!IsClear(start, bend) || !IsClear(bend, goal)) continue;
				cardinalRoute.Add(bend);
				cardinalRoute.Add(goal);
				return true;
			}

			// A two-turn lane has parallel first and last legs. Try the middle
			// before searching the graph's detour or nearby obstacle edges.
			if (TryLane((start + goal) * 0.5f)) return true;
			if (followsRoute)
			{
				for (int i = 1; i < route.Count; i++)
				{
					if (TryLane(route[i])) return true;
				}
			}
			else if (IsClear(start, goal))
			{
				// A clear diagonal has no graph corners to guide the turns.
				Vector2 low = Vector2.Min(start, goal);
				Vector2 high = Vector2.Max(start, goal);
				foreach (Rect box in cornerBounds)
				{
					if (box.xMax < low.x || box.xMin > high.x || box.yMax < low.y || box.yMin > high.y) continue;
					if (TryLane(Vector2.Max(low, box.min)) || TryLane(Vector2.Min(high, box.max))) return true;
				}
			}
			return false;

			bool TryLane(Vector2 lane)
			{
				for (int axis = 0; axis < 2; axis++)
				{
					Vector2 a = start, b = goal;
					a[axis] = b[axis] = lane[axis];
					if (a == start || b == goal || !IsClear(start, a) || !IsClear(a, b) || !IsClear(b, goal)) continue;
					cardinalRoute.Add(a);
					cardinalRoute.Add(b);
					cardinalRoute.Add(goal);
					return true;
				}
				return false;
			}
		}

		internal bool NeedsEvasion(Vector2 start) => !SafeRelativeMotion(start, Vector2.zero);

		public Vector2 CardinalEscape(Vector2 start, Vector2 goal, float range)
		{
			Vector2 best = Vector2.zero;
			float score = float.NegativeInfinity;
			Vector2 travel = Vector2.right * range;
			for (int i = 0; i < 4; i++)
			{
				float progress = Vector2.Dot(travel, goal - start);
				if (progress > score && SafeRelativeMotion(start, travel))
				{
					best = travel;
					score = progress;
				}
				travel = new Vector2(-travel.y, travel.x);
			}
			return best;
		}

		private bool SafeRelativeMotion(Vector2 start, Vector2 travel)
		{
			foreach ((Rect Bounds, Vector2 Travel) obstacle in traffic)
			{
				Vector2 relative = travel - obstacle.Travel;
				if (!Intersects(obstacle.Bounds, start, relative))
				{
					continue;
				}

				// Contact at t=0 intersects every segment. Only allow motion that
				// immediately reduces penetration through a nearest face.
				Rect box = obstacle.Bounds;
				Vector2 low = start - box.min;
				Vector2 high = box.max - start;
				float depth = Mathf.Min(Mathf.Min(low.x, low.y), Mathf.Min(high.x, high.y));
				bool separating = low.x == depth && relative.x < 0 || high.x == depth && relative.x > 0 ||
				                  low.y == depth && relative.y < 0 || high.y == depth && relative.y > 0;
				if (depth < 0 || !separating)
				{
					return false;
				}
			}

			return true;
		}

		// If holding position would be hit, test escape velocities in each obstacle's
		// moving frame. Prefer the safe heading making most progress towards the goal.
		public bool TryEvade(Vector2 start, Vector2 goal, float range, out Vector2 escape)
		{
			escape = start;
			if (range <= 0 || SafeRelativeMotion(start, Vector2.zero))
			{
				return false;
			}

			// A full-speed escape can overshoot a narrow gap. For existing contact,
			// try a small separation first, still checking the entire traffic horizon.
			foreach ((Rect Bounds, Vector2 Travel) obstacle in traffic)
			{
				if (!TryDockExit(start, obstacle.Bounds.min, obstacle.Bounds.max, out Vector2 exit))
				{
					continue;
				}

				float separation = Vector2.Distance(start, exit);
				if (separation < range && TryEscapeHeading(start, goal, separation, out escape))
				{
					return true;
				}

				break;
			}

			return TryEscapeHeading(start, goal, range, out escape);
		}

		private bool TryEscapeHeading(Vector2 start, Vector2 goal, float range, out Vector2 escape)
		{
			escape = start;
			float best = float.NegativeInfinity;
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					if (x == 0 && y == 0)
					{
						continue;
					}

					Vector2 travel = new Vector2(x, y).normalized * range;
					float   score  = Vector2.Dot(travel, goal - start);
					if (score <= best || !SafeRelativeMotion(start, travel))
					{
						continue;
					}

					best   = score;
					escape = start + travel;
				}
			}

			return best > float.NegativeInfinity;
		}

		public bool TryNext(Vector2 start, Vector2 goal, out Vector2 next)
		{
			if (enteringDock)
			{
				// Don't detour through the station if another shuttle occupies the berth.
				route.Clear();
				next = goal;
				return IsClear(start, goal);
			}

			goal = dockApproach ?? goal;
			next = goal;
			if (IsClear(start, goal))
			{
				route.Clear();
				return true;
			}

			// Route is stored backwards. Skip obsolete turns as soon as a shortcut opens.
			if (route.Count > 0 && route[0].Equals(goal))
			{
				while (route.Count > 1 && (route[route.Count - 1] - start).sqrMagnitude < 0.0001f)
				{
					route.RemoveAt(route.Count - 1);
				}

				for (int i = 1; i < route.Count; i++)
				{
					if ((route[i] - start).sqrMagnitude < 0.0001f || !IsClear(start, route[i]))
					{
						continue;
					}

					route.RemoveRange(i + 1, route.Count - i - 1);
					next = route[i];
					return true;
				}
			}

			route.Clear();
			if (IsClear(start, start) == false || IsClear(goal, goal) == false)
			{
				return false;
			}

			// An enclosed shuttle can wait indefinitely. Avoid repeating a failed graph search until the endpoints or the projected obstacles change.
			if (failedObstacles.Count == obstacles.Count && failedStart.Equals(start) && failedGoal.Equals(goal))
			{
				int i = 0;
				while (i < obstacles.Count && obstacles[i].Equals(failedObstacles[i]))
				{
					i++;
				}

				if (i == obstacles.Count)
				{
					return false;
				}
			}

			// Try short detours first. A corner outside this path-length budget cannot improve a solution within it,
			// even with unobstructed edges.
			float direct = Vector2.Distance(start, goal);
			float extra  = 32;
			while (true)
			{
				float limit = direct + extra;
				if (Search(start, goal, limit, out bool pruned))
				{
					next = route[route.Count - 1];
					return true;
				}

				if (!pruned)
				{
					failedStart = start;
					failedGoal  = goal;
					failedObstacles.Clear();
					failedObstacles.AddRange(obstacles);
					return false;
				}

				extra *= 4;
			}
		}

		private bool Search(Vector2 start, Vector2 goal, float limit, out bool pruned)
		{
			pruned = false;
			nodes.Clear();
			nodes.Add(new Node { Position = start, Parent = -1 });

			AddNode(goal, 0);
			foreach (Rect box in cornerBounds)
			{
				for (int corner = 0; corner < 4; corner++)
				{
					var   point     = new Vector2(corner < 2 ? box.xMin : box.xMax, corner % 2 == 0 ? box.yMin : box.yMax);
					float remaining = Vector2.Distance(point, goal);
					if (Vector2.Distance(start, point) + remaining > limit)
					{
						pruned = true;
					}
					else if (IsClear(point, point))
					{
						AddNode(point, remaining);
					}
				}
			}

			// A* with lazy visibility checks. Only test edges that could improve a path.
			// Not the same as Mob A* Pathfinding, as there are no already existing registers to work with.
			// See PressurePathfinder.cs if you are looking for pathfinding *within* a tilemap, not outside it.
			int current = 0;
			while (current != 1)
			{
				Node source = nodes[current];
				source.Closed  = true;
				nodes[current] = source;
				float best      = float.PositiveInfinity;
				int   candidate = -1;
				for (int i = 1; i < nodes.Count; i++)
				{
					Node node = nodes[i];
					if (node.Closed)
					{
						continue;
					}

					float cost     = source.Cost + Vector2.Distance(source.Position, node.Position);
					float estimate = cost + node.Remaining;
					if (estimate > limit && cost < node.Cost)
					{
						pruned = true;
					}
					else if (cost < node.Cost && estimate <= nodes[1].Cost && IsClear(source.Position, node.Position))
					{
						node.Cost     = cost;
						node.Estimate = estimate;
						node.Parent   = current;
						nodes[i]      = node;
					}

					if (node.Estimate >= best)
					{
						continue;
					}

					best      = node.Estimate;
					candidate = i;
				}

				if (candidate < 0)
				{
					return false;
				}

				current = candidate;
			}

			for (int i = 1; i != 0; i = nodes[i].Parent)
			{
				route.Add(nodes[i].Position);
			}

			return true;
		}

		private void AddNode(Vector2 position, float remaining)
		{
			nodes.Add(new Node
			{
				Position = position, Remaining              = remaining,
				Cost     = float.PositiveInfinity, Estimate = float.PositiveInfinity
			});
		}
	}
}
