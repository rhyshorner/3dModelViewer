using System;
using System.Threading;
using System.Windows;

namespace ModelViewer
{
	public partial class App : Application
	{
		private Mutex installerMutex;

		protected override void OnStartup(StartupEventArgs e)
		{
			base.OnStartup(e);

			// Setup checks for this handle. Multiple viewer instances can still run.
			installerMutex = new Mutex(false, "3dModelViewer.Personal.{7295A90E-1584-49A4-9743-A427B2F7E298}");
			var window = new MainWindow();
			MainWindow = window;
			window.Show();
			if (e.Args.Length > 0)
				window.OpenModel(e.Args[0]);
		}

		protected override void OnExit(ExitEventArgs e)
		{
			base.OnExit(e);
			installerMutex.Close();
		}
	}
}
