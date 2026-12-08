using System;
using System.Reflection;
using System.Windows;

namespace ModelViewer
{
	public partial class AboutWindow : Window
	{
		public AboutWindow()
		{
			InitializeComponent();
			var version = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
				typeof(AboutWindow).Assembly, typeof(AssemblyInformationalVersionAttribute));
			VersionText.Text = "Version " + version.InformationalVersion;
			RenderingText.Text = "WPF Viewport3D on .NET Framework 3.5\nCLR " +
				Environment.Version + " · " + (IntPtr.Size * 8) + "-bit";
		}
	}
}
