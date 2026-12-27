using TrackManiaMaker.Cli;
using TrackManiaMaker.Core;

var update = UpdateNotice.Wanted(AppContext.BaseDirectory, Console.IsErrorRedirected) ? Task.Run(() => UpdateCheck.Find(AppInfo.Version)) : null;
var exitCode = CliApp.Run(args);
if (update is not null)
    await UpdateNotice.Show(update, Console.Error);
return exitCode;
