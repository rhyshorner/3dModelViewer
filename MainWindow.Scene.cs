using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ModelViewer
{
	public partial class MainWindow
	{
		private ViewerScene scene;
		private string modelFile;
		private readonly HashSet<SceneItem> selection = new HashSet<SceneItem>();
		private readonly HashSet<SceneItem> isolated = new HashSet<SceneItem>();
		private readonly Dictionary<SceneItem, TreeRow> rows = new Dictionary<SceneItem, TreeRow>();
		private Dictionary<SceneItem, bool> savedVisibility;
		private bool syncingTree;

		private void LoadModel(string path)
		{
			// Finish importing and validating before replacing the current document.
			ViewerScene loaded = ViewerScene.Import(path);
			scene = loaded;
			modelFile = Path.GetFileName(path);
			modelRadius = new Vector3D(scene.Bounds.SizeX, scene.Bounds.SizeY, scene.Bounds.SizeZ).Length / 2;
			modelCentre = scene.Bounds.Location + new Vector3D(scene.Bounds.SizeX, scene.Bounds.SizeY, scene.Bounds.SizeZ) / 2;

			selection.Clear();
			isolated.Clear();
			savedVisibility = null;
			rows.Clear();
			displays.Clear();
			ResetExplosionForModel();
			ResetMeasureForModel();
			syncingTree = true;
			SceneTree.Items.Clear();
			SceneTree.Items.Add(CreateTreeRow(scene.Root, 0));
			syncingTree = false;

			TreeEmpty.Visibility = Visibility.Collapsed;
			EmptyView.Visibility = Visibility.Collapsed;
			BuildGrid();
			UpdateSelection();
			ResetView();
		}

		private TreeViewItem CreateTreeRow(SceneItem item, int depth)
		{
			var row = new TreeRow();
			row.Item = new TreeViewItem { Tag = item, IsExpanded = depth < 2 };
			row.Label = new Border { Background = Brushes.Transparent, CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 3, 7, 3) };
			var title = new TextBlock { Text = item.Name, VerticalAlignment = VerticalAlignment.Center };
			row.Label.Child = title;
			row.Label.ToolTip = item.Name + " · Ctrl-click to add or remove from selection";
			row.Label.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
			{
				if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
				{
					SetSelection(item, true, true);
					e.Handled = true;
				}
				else if (row.Item.IsSelected)
				{
					SetSelection(item, false, true);
				}
			};

			row.Check = new CheckBox { IsChecked = true, Focusable = false, Margin = new Thickness(1, 0, 2, 0) };
			row.Check.ToolTip = "Toggle " + item.Name + " visibility. Parent visibility also applies.";
			row.Check.Click += delegate
			{
				if (syncingTree)
					return;

				RememberVisibility();
				isolated.Clear();
				SetLocalVisibility(item, row.Check.IsChecked == true);
				UpdateSelection();
			};

			var header = new DockPanel { LastChildFill = true, Background = Brushes.Transparent };
			header.Children.Add(row.Check);
			header.Children.Add(row.Label);
			row.Item.Header = header;
			rows.Add(item, row);
			foreach (var child in item.Children)
				row.Item.Items.Add(CreateTreeRow(child, depth + 1));

			return row.Item;
		}

		private void SceneTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
		{
			var row = e.NewValue as TreeViewItem;
			if (!syncingTree && row != null)
				SetSelection((SceneItem)row.Tag, false, false);
		}

		private void SetSelection(SceneItem item, bool extend, bool reveal)
		{
			if (!extend)
				selection.Clear();
			if (item != null && !selection.Add(item) && extend)
				selection.Remove(item);

			if (reveal)
			{
				syncingTree = true;
				var current = SceneTree.SelectedItem as TreeViewItem;
				if (item != null && selection.Contains(item))
				{
					for (var parent = item.Parent; parent != null; parent = parent.Parent)
						rows[parent].Item.IsExpanded = true;

					var treeItem = rows[item].Item;
					treeItem.IsSelected = true;
					if (ExplorerPane.Visibility == Visibility.Visible)
						treeItem.BringIntoView();
				}
				else if (current != null && (!extend || object.ReferenceEquals(current.Tag, item)))
				{
					current.IsSelected = false;
				}
				syncingTree = false;
			}

			UpdateSelection();
		}

		private void SelectAt(Point point)
		{
			SceneItem hit;
			FindSurfaceHit(point, SurfaceOpacity.Value == 0, out hit);
			SetSelection(hit, (Keyboard.Modifiers & ModifierKeys.Control) != 0, true);
		}

		private RayMeshGeometry3DHitTestResult FindSurfaceHit(Point point, bool usePickViewport, out SceneItem item)
		{
			item = null;
			if (Viewport.ActualWidth <= 0 || Viewport.ActualHeight <= 0)
				return null;
			SceneItem hit = null;
			RayMeshGeometry3DHitTestResult closest = null;
			double nearest = double.PositiveInfinity;
			var viewport = Viewport;
			if (usePickViewport)
			{
				var size = new Size(Viewport.ActualWidth, Viewport.ActualHeight);
				pickViewport.Camera = Viewport.Camera;
				pickViewport.Measure(size);
				pickViewport.Arrange(new Rect(size));
				viewport = pickViewport;
			}

			VisualTreeHelper.HitTest(viewport, null, delegate(HitTestResult result)
			{
				var ray = result as RayMeshGeometry3DHitTestResult;
				SceneItem part;
				if (ray != null && hitParts.TryGetValue(ray.ModelHit, out part) && ray.DistanceToRayOrigin < nearest)
				{
					hit = part;
					closest = ray;
					nearest = ray.DistanceToRayOrigin;
				}
				return HitTestResultBehavior.Continue;
			}, new PointHitTestParameters(point));

			item = hit;
			return closest;
		}

		private static bool Includes(HashSet<SceneItem> items, SceneItem item)
		{
			for (var current = item; current != null; current = current.Parent)
			{
				if (items.Contains(current))
					return true;
			}

			return false;
		}

		private bool IsPartVisible(SceneItem item)
		{
			if (isolated.Count != 0)
				return Includes(isolated, item);

			for (var current = item; current != null; current = current.Parent)
			{
				if (!current.Visible)
					return false;
			}
			return true;
		}

		private bool HasIsolatedDescendant(SceneItem item)
		{
			foreach (var isolatedItem in isolated)
			{
				for (var parent = isolatedItem.Parent; parent != null; parent = parent.Parent)
				{
					if (parent == item)
						return true;
				}
			}
			return false;
		}

		private Rect3D VisibleBounds()
		{
			var bounds = Rect3D.Empty;
			if (scene != null)
			{
				foreach (var part in scene.Parts)
				{
					if (IsPartVisible(part))
						bounds.Union(PartBounds(part, true));
				}
			}

			return bounds;
		}

		private static Rect3D PartBounds(SceneItem part, bool displayed)
		{
			var bounds = part.Bounds;
			if (displayed)
				bounds.Offset(part.Component.Offset);
			return bounds;
		}

		private Rect3D SelectedBounds(bool displayed)
		{
			var bounds = Rect3D.Empty;
			if (scene != null && selection.Count != 0)
			{
				foreach (var part in scene.Parts)
				{
					if (Includes(selection, part))
						bounds.Union(PartBounds(part, displayed));
				}
			}
			return bounds;
		}

		private void ShowAll_Click(object sender, RoutedEventArgs e)
		{
			if (scene == null)
				return;

			RememberVisibility();
			isolated.Clear();
			foreach (var item in rows.Keys)
				item.Visible = true;

			UpdateSelection();
		}

		private void HideSelected_Click(object sender, RoutedEventArgs e)
		{
			if (selection.Count == 0)
				return;

			RememberVisibility();
			isolated.Clear();
			foreach (var item in selection)
				SetLocalVisibility(item, false);

			UpdateSelection();
		}

		private void IsolateSelected_Click(object sender, RoutedEventArgs e)
		{
			if (selection.Count == 0)
				return;

			RememberVisibility();
			isolated.Clear();
			isolated.UnionWith(selection);
			UpdateSelection();
		}

		private void RememberVisibility()
		{
			if (isolated.Count != 0)
				return;

			savedVisibility = new Dictionary<SceneItem, bool>(rows.Count);
			foreach (var item in rows.Keys)
				savedVisibility.Add(item, item.Visible);
		}

		private void RestoreVisibility_Click(object sender, RoutedEventArgs e)
		{
			isolated.Clear();
			if (savedVisibility != null)
			{
				foreach (var entry in savedVisibility)
					entry.Key.Visible = entry.Value;
				savedVisibility = null;
			}

			UpdateSelection();
		}

		private static void SetLocalVisibility(SceneItem item, bool visible)
		{
			item.Visible = visible;
			if (visible)
			{
				for (var parent = item.Parent; parent != null; parent = parent.Parent)
					parent.Visible = true;
			}
		}

		private void UpdateSelection()
		{
			syncingTree = true;
			foreach (var entry in rows)
			{
				bool visible = IsPartVisible(entry.Key);
				bool containsIsolated = !visible && isolated.Count != 0 && HasIsolatedDescendant(entry.Key);
				bool selected = selection.Contains(entry.Key);
				entry.Value.Check.IsChecked = containsIsolated ? (bool?)null : isolated.Count == 0 ? entry.Key.Visible : visible;
				if (selected)
					entry.Value.Label.SetResourceReference(Border.BackgroundProperty, "Selection");
				else
					entry.Value.Label.Background = Brushes.Transparent;
				entry.Value.Item.SetResourceReference(ForegroundProperty, selected ? "SelectionText" : visible ? "Text" : "Muted");
				entry.Value.Label.Opacity = visible || selected || containsIsolated ? 1 : 0.65;
				entry.Value.Item.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
			}
			syncingTree = false;

			UpdateObjectInfo();
			if (scene != null)
			{
				foreach (var component in scene.Components)
					component.Selected = false;
				foreach (var part in scene.Parts)
					part.Component.Selected |= Includes(selection, part);
			}
			if (ExplosionScope.SelectedIndex == 1)
				RetargetExplosion();
			RefreshRendering();
		}

		private void UpdateObjectInfo()
		{
			ShowAllButton.IsEnabled = scene != null;
			RestoreButton.IsEnabled = savedVisibility != null || isolated.Count != 0;
			HideButton.IsEnabled = IsolateButton.IsEnabled = selection.Count != 0;
			var bounds = SelectedBounds(false);
			FitSelectionButton.IsEnabled = !bounds.IsEmpty;
			if (selection.Count == 0)
			{
				ObjectName.Text = "";
				ObjectInfo.Text = "Select a node or mesh to inspect it.";
				return;
			}

			SceneItem single = null;
			if (selection.Count == 1)
			{
				foreach (var item in selection)
					single = item;
			}
			ObjectName.Text = single == null ? selection.Count + " objects selected" : single.Name;

			int count = 0;
			long vertices = 0;
			long triangles = 0;
			var materials = new HashSet<string>(StringComparer.Ordinal);
			foreach (var part in scene.Parts)
			{
				if (!Includes(selection, part))
					continue;

				count++;
				vertices += part.Mesh.Geometry.Positions.Count;
				triangles += part.Mesh.Geometry.TriangleIndices.Count / 3;
				if (!string.IsNullOrEmpty(part.Mesh.Material))
					materials.Add(part.Mesh.Material);
			}

			ObjectInfo.Text = string.Format("{0:N0} meshes · {1:N0} vertices · {2:N0} triangles", count, vertices, triangles);
			if (materials.Count != 0)
			{
				var names = new List<string>(materials);
				names.Sort(StringComparer.Ordinal);
				int shown = Math.Min(3, names.Count);
				ObjectInfo.Text += "\nMaterial  " + string.Join(", ", names.GetRange(0, shown).ToArray());
				if (shown < names.Count)
					ObjectInfo.Text += " +" + (names.Count - shown);
			}
			if (!bounds.IsEmpty)
				ObjectInfo.Text += string.Format("\nAssembled XYZ size  {0:G4} × {1:G4} × {2:G4}", bounds.SizeX, bounds.SizeY, bounds.SizeZ);
			if (single != null)
			{
				var centre = single.World.Transform(new Point3D());
				ObjectInfo.Text += string.Format("\nAssembled XYZ origin  {0:G4}, {1:G4}, {2:G4}", centre.X, centre.Y, centre.Z);
			}
			ObjectInfo.Text += "\n" + scene.CoordinateDescription;
		}

		private sealed class TreeRow
		{
			public TreeViewItem Item;
			public CheckBox Check;
			public Border Label;
		}

	}
}
