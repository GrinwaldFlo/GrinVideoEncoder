using System.ComponentModel;
using System.Diagnostics;

namespace GrinVideoEncoder.Utils;

/// <summary>
/// Result of an external command.
/// </summary>
public sealed record CommandResult(int ExitCode, string StandardOutput, string StandardError = "")
{
	/// <summary>
	/// Standard output followed by standard error.
	/// </summary>
	public string Output => StandardOutput + StandardError;
}

/// <summary>
/// Runs external commands. Both output streams are read at the same time, so a command that writes a lot to
/// one of them cannot block on a full pipe.
/// </summary>
public static class ProcessRunner
{
	/// <summary>
	/// Runs a command with its arguments given as one string, parsed by the platform rules.
	/// </summary>
	public static Task<CommandResult> RunAsync(string fileName, string arguments, TimeSpan? timeout = null)
	{
		var startInfo = CreateStartInfo(fileName);
		startInfo.Arguments = arguments;
		return RunAsync(startInfo, timeout);
	}

	/// <summary>
	/// Runs a command with each argument passed as is, so paths containing spaces or quotes stay intact.
	/// </summary>
	public static Task<CommandResult> RunAsync(string fileName, IEnumerable<string> arguments, TimeSpan? timeout = null)
	{
		var startInfo = CreateStartInfo(fileName);
		foreach (string argument in arguments)
			startInfo.ArgumentList.Add(argument);
		return RunAsync(startInfo, timeout);
	}

	/// <summary>
	/// Runs a long command and passes each line of its standard error to <paramref name="onErrorLine"/>, without keeping
	/// the output. Standard error is read to its end before returning, so the last lines a failing command writes are not lost.
	/// Standard output is read and discarded. A carriage return also ends a line, as in FFmpeg's progress lines.
	/// </summary>
	/// <returns>The exit code, or -1 with the reason in <see cref="CommandResult.StandardError"/> if the command could not start.</returns>
	/// <exception cref="OperationCanceledException">The token was cancelled; the command and its children are killed.</exception>
	public static async Task<CommandResult> RunStreamingAsync(string fileName, string arguments, Action<string> onErrorLine, CancellationToken cancellationToken)
	{
		var startInfo = CreateStartInfo(fileName);
		startInfo.Arguments = arguments;
		using var process = new Process { StartInfo = startInfo };
		try
		{
			process.Start();
		}
		catch (Win32Exception ex)
		{
			return new CommandResult(-1, string.Empty, ex.Message);
		}

		try
		{
			var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
			string? line;
			while ((line = await process.StandardError.ReadLineAsync(cancellationToken)) != null)
			{
				onErrorLine(line);
			}
			await output;
			await process.WaitForExitAsync(cancellationToken);
			return new CommandResult(process.ExitCode, string.Empty);
		}
		catch (OperationCanceledException)
		{
			KillIfRunning(process);
			throw;
		}
	}

	private static void KillIfRunning(Process process)
	{
		try
		{
			process.Kill(entireProcessTree: true);
		}
		catch (InvalidOperationException)
		{
			// Already exited
		}
	}

	private static ProcessStartInfo CreateStartInfo(string fileName) => new(fileName)
	{
		UseShellExecute = false,
		RedirectStandardOutput = true,
		RedirectStandardError = true,
		CreateNoWindow = true
	};

	private static async Task<CommandResult> RunAsync(ProcessStartInfo startInfo, TimeSpan? timeout)
	{
		using var process = new Process { StartInfo = startInfo };
		using var timeoutCts = timeout is null ? new CancellationTokenSource() : new CancellationTokenSource(timeout.Value);
		try
		{
			process.Start();
			var output = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
			var error = process.StandardError.ReadToEndAsync(timeoutCts.Token);
			await process.WaitForExitAsync(timeoutCts.Token);
			return new CommandResult(process.ExitCode, await output, await error);
		}
		catch (OperationCanceledException)
		{
			KillIfRunning(process);
			return new CommandResult(-1, string.Empty, $"{startInfo.FileName} did not answer within {timeout?.TotalSeconds:F0} seconds.");
		}
		catch (Win32Exception ex)
		{
			return new CommandResult(-1, string.Empty, ex.Message);
		}
	}
}
