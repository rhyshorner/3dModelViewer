using Assimp;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ModelViewer
{
	public partial class MainWindow : Window
	{
		private bool uiReady;
		private bool darkTheme;
		private GridLength explorerWidth;

		public MainWindow()
		{
			InitializeComponent();
			uiReady = true;
			InitializeMeasurementOverlay();
			InitializeAxes();
			ApplyRenderingPreset(RenderingPreset.XRay);
			UpdateCamera();
			UpdateSelection();
			UpdateStatus();
		}

		protected override void OnClosed(EventArgs e)
		{
			StopCameraAnimation();
			StopExplosionAnimation();
			CancelQueuedMeasurementHover();
			CancelMeasurementFeatures();
			base.OnClosed(e);
		}

		private void OpenFile_Click(object sender, RoutedEventArgs e)
		{
			var dialog = new OpenFileDialog { CheckFileExists = true };
			try
			{
				dialog.Filter = GetModelFileFilter();
			}
			catch (Exception ex)
			{
				string error = GetImportError(ex);
				if (error == null)
					throw;

				MessageBox.Show(this, error, "Could not open model",
					MessageBoxButton.OK, MessageBoxImage.Error);
				return;
			}
			if (dialog.ShowDialog(this) == true)
				OpenModel(dialog.FileName);
		}

		internal void OpenModel(string path)
		{
			try
			{
				LoadModel(Path.GetFullPath(path));
			}
			catch (Exception ex)
			{
				string error = GetImportError(ex);
				if (error == null)
					throw;

				MessageBox.Show(this, error, "Could not open model",
					MessageBoxButton.OK, MessageBoxImage.Error);
			}
		}

		private void About_Click(object sender, RoutedEventArgs e)
		{
			new AboutWindow { Owner = this }.ShowDialog();
		}

		private static string GetModelFileFilter()
		{
			var extensions = ViewerScene.GetSupportedExtensions();
			var filters = new List<string>();
			AddModelFilter(filters, "All Supported Models", extensions);

			AddFormatFilter(filters, extensions, "glTF", ".glb", ".gltf");
			AddFormatFilter(filters, extensions, "STL", ".stl");
			AddFormatFilter(filters, extensions, "Wavefront OBJ", ".obj");
			AddFormatFilter(filters, extensions, "FBX", ".fbx");
			AddFormatFilter(filters, extensions, "COLLADA", ".dae", ".zae");
			AddFormatFilter(filters, extensions, "PLY", ".ply");
			AddFormatFilter(filters, extensions, "3D Studio", ".3ds");
			AddModelFilter(filters, "Other Supported Models", extensions);
			filters.Add("All Files (*.*)|*.*");
			return string.Join("|", filters.ToArray());
		}

		private static void AddFormatFilter(List<string> filters, List<string> remaining,
			string label, params string[] formats)
		{
			var supported = new List<string>();
			foreach (string extension in formats)
				if (remaining.Remove(extension))
					supported.Add(extension);

			AddModelFilter(filters, label, supported);
		}

		private static void AddModelFilter(List<string> filters, string label, List<string> extensions)
		{
			if (extensions.Count == 0)
				return;

			string patterns = "*" + string.Join(";*", extensions.ToArray());
			filters.Add(label + "|" + patterns);
		}

		private static string GetImportError(Exception error)
		{
			for (var cause = error; cause != null; cause = cause.InnerException)
			{
				if (cause is DllNotFoundException || cause is BadImageFormatException ||
					cause is EntryPointNotFoundException)
				{
					string architecture = IntPtr.Size == 8 ? "x64" : "x86";
					return "The native Assimp library could not be loaded. Check that its dependencies " +
						"are installed and the " + architecture + " assimp.dll is in runtimes\\win-" +
						architecture + "\\native next to the viewer.";
				}
			}

			const string importPrefix = "Error importing file:";
			if (error is AssimpException && error.Message.StartsWith(importPrefix, StringComparison.Ordinal))
			{
				string detail = error.Message.Substring(importPrefix.Length).Trim();
				string message = "Assimp could not read this model. The format may be unsupported, " +
					"the file may be damaged, or a companion file may be missing.";
				return detail.Length == 0 ? message : message + "\n\n" + detail;
			}

			if (error is AssimpException || error is IOException || error is UnauthorizedAccessException ||
			    error is ArgumentException || error is NotSupportedException)
				return error.Message;

			return null;
		}

		private void Window_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.Key == Key.Escape && (LightingPopup.IsOpen || SettingsPopup.IsOpen || ExplosionPopup.IsOpen))
			{
				SettingsPanel_KeyDown(sender, e);
				return;
			}
			if (e.Key == Key.Escape && measureActive)
			{
				MeasureClear_Click(this, e);
				e.Handled = true;
				return;
			}

			var modifiers = Keyboard.Modifiers;
			if (modifiers == ModifierKeys.Control && e.Key == Key.O)
				OpenFile_Click(this, e);
			else if (modifiers == ModifierKeys.Control && e.Key == Key.E)
				Explorer_Click(this, e);
			else if (Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement is ComboBoxItem ||
				Keyboard.FocusedElement is MenuItem || LightingPopup.IsOpen || SettingsPopup.IsOpen || ExplosionPopup.IsOpen)
				return;
			else if (modifiers == ModifierKeys.None && e.Key == Key.F)
				FitToView();
			else if (modifiers == ModifierKeys.Shift && e.Key == Key.F)
				FitSelected_Click(this, e);
			else if (modifiers == ModifierKeys.None && e.Key == Key.Home)
				ResetView();
			else if (modifiers == ModifierKeys.None && e.Key == Key.P)
				Projection_Click(this, e);
			else
				return;

			e.Handled = true;
		}

		private void Explorer_Click(object sender, RoutedEventArgs e)
		{
			bool opening = ExplorerPane.Visibility != Visibility.Visible;
			if (opening)
			{
				ExplorerColumn.MinWidth = 204;
				ExplorerColumn.Width = explorerWidth;
			}
			else
			{
				explorerWidth = new GridLength(ExplorerColumn.ActualWidth);
				ExplorerColumn.MinWidth = 0;
				ExplorerColumn.Width = new GridLength(0);
			}

			ExplorerPane.Visibility = opening ? Visibility.Visible : Visibility.Collapsed;
			ExplorerSplitter.Visibility = ExplorerPane.Visibility;
			ShowExplorerButton.Visibility = opening ? Visibility.Collapsed : Visibility.Visible;
			if (opening)
				SceneTree.Focus();
			else
				ShowExplorerButton.Focus();
		}

		private void LightingSettings_Click(object sender, RoutedEventArgs e)
		{
			ExplosionPopup.IsOpen = false;
			SettingsPopup.IsOpen = false;
			LightingPopup.IsOpen = true;
		}

		private void ViewportSettings_Click(object sender, RoutedEventArgs e)
		{
			ExplosionPopup.IsOpen = false;
			LightingPopup.IsOpen = false;
			SettingsPopup.IsOpen = true;
		}

		private void Theme_Click(object sender, RoutedEventArgs e)
		{
			darkTheme = !darkTheme;
			string theme = darkTheme ? "Dark" : "Light";
			Resources.MergedDictionaries[0] = new ResourceDictionary
			{
				Source = new Uri("/3dModelViewer;component/Themes/" + theme + ".xaml", UriKind.Relative)
			};

			ThemeButton.Content = darkTheme ? "Light mode" : "Dark mode";
			ThemeButton.ToolTip = darkTheme ? "Switch to light mode" : "Switch to dark mode";
			ThemeButton.Tag = darkTheme
				? "M12,7 A5,5 0 1 1 11.99,7 Z M12,1 V4 M12,20 V23 M1,12 H4 M20,12 H23 M4,4 L6,6 M18,18 L20,20 M4,20 L6,18 M18,6 L20,4"
				: "M19.5,15.5 A8,8 0 0 1 8.5,4.5 A8,8 0 1 0 19.5,15.5 Z";
			ApplyViewportTheme();
			RefreshRendering();
		}

		private void LightingPopup_Opened(object sender, EventArgs e)
		{
			LightingPreset.Focus();
		}

		private void SettingsPopup_Opened(object sender, EventArgs e)
		{
			((TabItem)ViewportSettingsTabs.SelectedItem).Focus();
		}

		private void SettingsPanel_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.Key != Key.Escape)
				return;

			var button = ExplosionPopup.IsOpen ? ExplosionButton : LightingPopup.IsOpen ? LightingButton : SettingsButton;
			ExplosionPopup.IsOpen = false;
			LightingPopup.IsOpen = false;
			SettingsPopup.IsOpen = false;
			button.Focus();
			e.Handled = true;
		}
	}
}
