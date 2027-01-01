using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Windows.Foundation;
using Windows.Services.Store;

static class UpdateCheck
{
    const string StoreListing = "ms-windows-store://pdp/?ProductId=9N8VS24WZCC3";
    public const string StoreWebsite = "https://apps.microsoft.com/detail/9N8VS24WZCC3";
    const string StorePromptMarker = "store-offer-seen.txt";

    public static bool StorePromptNeeded(string dataFolder)
    {
        return !File.Exists(Path.Combine(dataFolder, StorePromptMarker));
    }

    public static void RememberStorePrompt(string dataFolder)
    {
        Directory.CreateDirectory(dataFolder);
        File.WriteAllText(Path.Combine(dataFolder, StorePromptMarker), "");
    }

    // Null means no offer, false means optional, and true means the Store marked it mandatory.
    public static async Task<bool?> FindStoreUpdateAsync()
    {
        try
        {
            var operation = StoreContext.GetDefault().GetAppAndOptionalStorePackageUpdatesAsync();
            var completion = new TaskCompletionSource<IReadOnlyList<StorePackageUpdate>>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = (query, status) =>
            {
                try
                {
                    completion.TrySetResult(status == AsyncStatus.Completed ? query.GetResults() : null);
                }
                catch (COMException) { completion.TrySetResult(null); }
                catch (UnauthorizedAccessException) { completion.TrySetResult(null); }
            };

            if (await Task.WhenAny(completion.Task, Task.Delay(4000)) != completion.Task) return null;
            var updates = await completion.Task;
            if (updates == null || updates.Count == 0) return null;
            foreach (var update in updates)
                if (update.Mandatory) return true;
            return false;
        }
        catch (COMException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (OperationCanceledException) { return null; }
    }

    public static void OpenStore(IWin32Window owner)
    {
        if (TryOpen(StoreListing) || TryOpen(StoreWebsite)) return;
        MessageBox.Show(owner, "Windows couldn't open the Store page. Visit " + StoreWebsite,
            "Controller Battery", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    static bool TryOpen(string url)
    {
        try { Process.Start(url); return true; }
        catch (Win32Exception) { return false; }
    }
}
