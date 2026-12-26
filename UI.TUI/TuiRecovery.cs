namespace UI.TUI;

using System.Net.Sockets;
using Engine.Protocol;

internal sealed record RecoveryReconnectResult(
    bool Success,
    bool Authenticated,
    Guid? PlayerId,
    string? DisplayName,
    string? FriendTag,
    string? ErrorMessage,
    bool ConnectionFailed);

internal static class TuiRecovery
{
    /// <summary>Number of automatic reconnect attempts before falling back to the recovery menu.</summary>
    public const int AutoReconnectAttempts = 3;

    /// <summary>Returns the backoff delay for an automatic reconnect attempt (1s, 2s, 4s).</summary>
    /// <param name="attemptNumber">One-based attempt number.</param>
    /// <returns>Delay before the attempt.</returns>
    public static TimeSpan GetAutoReconnectDelay(int attemptNumber)
    {
        var exponent = Math.Clamp(attemptNumber - 1, 0, 2);
        return TimeSpan.FromSeconds(1 << exponent);
    }

    /// <summary>Determines whether bounded auto-reconnect should be attempted.</summary>
    /// <param name="inActiveGame">True when an active game id is tracked.</param>
    /// <param name="inLobby">True when a lobby is active.</param>
    /// <param name="hasCredentials">True when saved username/password are available.</param>
    /// <returns>True to attempt automatic reconnect.</returns>
    public static bool ShouldAutoReconnect(bool inActiveGame, bool inLobby, bool hasCredentials)
        => (inActiveGame || inLobby) && hasCredentials;

    /// <summary>Formats the attempt status line shown during bounded auto-reconnect.</summary>
    /// <param name="attemptNumber">One-based attempt number.</param>
    /// <param name="totalAttempts">Total attempt count.</param>
    /// <returns>Status text.</returns>
    public static string DescribeAutoReconnect(int attemptNumber, int totalAttempts = AutoReconnectAttempts)
        => $"Reconnecting... (attempt {attemptNumber}/{totalAttempts})";

    public static bool IsConnectionException(Exception ex)
        => ex is IOException
            or SocketException
            or TimeoutException
            or ObjectDisposedException
            || (ex is InvalidOperationException && ex.Message.Contains("not connected", StringComparison.OrdinalIgnoreCase));

    public static string[] BuildRecoveryOptions(bool timedOut, bool inActiveGame)
    {
        var options = new List<string>();
        if (timedOut && inActiveGame)
        {
            options.Add("Retry");
        }

        options.Add("Reconnect & Resume");
        options.Add("Return to Main Menu");
        return options.ToArray();
    }

    public static string DescribeConnectionFailure(Exception ex, bool inActiveGame)
    {
        var headline = ex is TimeoutException
            ? "The server did not respond in time."
            : "The connection to the server was lost.";
        if (!inActiveGame)
        {
            return headline;
        }

        return ex is TimeoutException
            ? headline + " You can retry the current view, reconnect, or return to the main menu."
            : headline + " The server autosaves your game when the connection drops. Reconnect to resume, or return to the main menu.";
    }

    public static async Task<RecoveryReconnectResult> ReconnectAndAuthenticateAsync(
        GameServerClient client,
        string host,
        int port,
        string? username,
        string? password,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        try
        {
            client.Disconnect();
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(TimeSpan.FromSeconds(15));
            await client.ConnectAsync(host, port, connectCts.Token);
        }
        catch (Exception ex) when (IsConnectionException(ex) || ex is OperationCanceledException or ProtocolHandshakeException)
        {
            return new RecoveryReconnectResult(false, false, null, null, null, $"Could not reconnect: {ex.Message}", true);
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            return new RecoveryReconnectResult(true, false, null, null, null, null, false);
        }

        try
        {
            var response = await client.SendAsync(
                new AuthenticateProfileRequest { Username = username, Password = password },
                cancellationToken,
                TimeSpan.FromSeconds(10));
            if (response is ProfileAuthenticatedResponse authenticated && authenticated.PlayerId != Guid.Empty)
            {
                return new RecoveryReconnectResult(
                    true,
                    true,
                    authenticated.PlayerId,
                    authenticated.DisplayName,
                    authenticated.FriendTag,
                    null,
                    false);
            }

            var error = response is LobbyErrorEvent lobbyError
                ? $"Login failed ({lobbyError.Code}): {lobbyError.Message}"
                : $"Unexpected login response: {response.GetType().Name}";
            return new RecoveryReconnectResult(true, false, null, null, null, error, false);
        }
        catch (Exception ex) when (IsConnectionException(ex))
        {
            return new RecoveryReconnectResult(false, false, null, null, null, $"Reconnect failed: {ex.Message}", true);
        }
    }
}
