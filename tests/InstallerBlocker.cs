// Disposable process-name fixture: no document access, no windows, no IPC.
using System.Threading;
class InstallerBlocker { static void Main() { Thread.Sleep(300000); } }
