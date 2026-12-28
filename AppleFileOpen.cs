#if IOS
using Foundation;
using UIKit;
using UniformTypeIdentifiers;

namespace FSG_PushbackCreator;

/// <summary>
/// iOS file import. MAUI FilePicker opens the original in place, so an iCloud
/// file that is not local only starts a download and never reaches the app.
/// Import copies the file into the sandbox after the download finishes.
/// </summary>
internal static class AppleFileOpen
{
	static UIDocumentPickerViewController? _picker;
	static PickerDelegate? _delegate;

	public static async Task<Stream?> PickCopyAsync()
	{
		var url = await PickUrlAsync();
		if (url is null)
			return null;

		var accessed = url.StartAccessingSecurityScopedResource();
		try
		{
			var path = url.Path;
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
				throw new InvalidOperationException("The selected file could not be copied into the app.");

			var copy = new MemoryStream();
			await using (var source = File.OpenRead(path))
				await source.CopyToAsync(copy);
			copy.Position = 0;
			return copy;
		}
		finally
		{
			if (accessed)
				url.StopAccessingSecurityScopedResource();
		}
	}

	static Task<NSUrl?> PickUrlAsync()
	{
		var tcs = new TaskCompletionSource<NSUrl?>();
		MainThread.BeginInvokeOnMainThread(() =>
		{
			var presenter = Microsoft.Maui.ApplicationModel.Platform.GetCurrentUIViewController();
			if (presenter is null)
			{
				tcs.TrySetResult(null);
				return;
			}

			var picker = new UIDocumentPickerViewController(new[] { UTTypes.Data, UTTypes.Zip }, asCopy: true);
			picker.AllowsMultipleSelection = false;
			var del = new PickerDelegate(tcs);
			picker.Delegate = del;
			_picker = picker;
			_delegate = del;
			presenter.PresentViewController(picker, true, null);
		});
		return tcs.Task;
	}

	sealed class PickerDelegate : UIDocumentPickerDelegate
	{
		readonly TaskCompletionSource<NSUrl?> _tcs;

		public PickerDelegate(TaskCompletionSource<NSUrl?> tcs) => _tcs = tcs;

		public override void DidPickDocument(UIDocumentPickerViewController controller, NSUrl[] urls)
		{
			_picker = null;
			_delegate = null;
			_tcs.TrySetResult(urls is { Length: > 0 } ? urls[0] : null);
		}

		public override void WasCancelled(UIDocumentPickerViewController controller)
		{
			_picker = null;
			_delegate = null;
			_tcs.TrySetResult(null);
		}
	}
}
#endif
