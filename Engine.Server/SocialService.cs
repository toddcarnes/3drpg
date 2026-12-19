// <copyright file="SocialService.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

/// <summary>Persistent server-local player profile.</summary>
/// <param name="PlayerId">Stable player id.</param>
/// <param name="DisplayName">Display name.</param>
/// <param name="FriendTag">Unique friend tag/discriminator.</param>
/// <param name="Avatar">Optional avatar id/url (sanitized).</param>
/// <param name="Color">Optional color string (sanitized).</param>
/// <param name="CreatedAtUtc">Creation UTC time.</param>
/// <param name="LastLoginUtc">Last login UTC time.</param>
public sealed record PlayerProfile(
    Guid PlayerId,
    string DisplayName,
    string FriendTag,
    string? Avatar,
    string? Color,
    DateTime CreatedAtUtc,
    DateTime LastLoginUtc);

/// <summary>Result of a profile/social operation.</summary>
/// <param name="Success">Whether the operation succeeded.</param>
/// <param name="Profile">Profile when applicable.</param>
/// <param name="AuthToken">Issued auth token (only returned on create/rotate).</param>
/// <param name="ErrorCode">Structured error code.</param>
/// <param name="Error">Error message.</param>
public sealed record SocialOperationResult(
    bool Success,
    PlayerProfile? Profile = null,
    string? AuthToken = null,
    string? ErrorCode = null,
    string? Error = null);

/// <summary>Pending friend request.</summary>
/// <param name="FromPlayerId">Requester id.</param>
/// <param name="ToPlayerId">Recipient id.</param>
/// <param name="CreatedAtUtc">Creation UTC time.</param>
public sealed record FriendRequestInfo(Guid FromPlayerId, Guid ToPlayerId, DateTime CreatedAtUtc);

/// <summary>Transient presence states.</summary>
public enum PlayerPresence
{
    /// <summary>Offline/disconnected.</summary>
    Offline,

    /// <summary>Online in menus/lobby browser.</summary>
    Online,

    /// <summary>In a lobby.</summary>
    InLobby,

    /// <summary>In a running game session as Player.</summary>
    InGame,

    /// <summary>Watching as Spectator.</summary>
    Spectating,

    /// <summary>Away/idle.</summary>
    Away,

    /// <summary>Appear offline to friends while connected.</summary>
    AppearOffline,
}

/// <summary>Presence entry for a player.</summary>
/// <param name="PlayerId">Player id.</param>
/// <param name="Status">Presence status.</param>
/// <param name="UpdatedAtUtc">Last update UTC time.</param>
public sealed record PresenceEntry(Guid PlayerId, PlayerPresence Status, DateTime UpdatedAtUtc);

/// <summary>
/// Server-local persistent profiles, auth tokens, friends, blocks, invite requests,
/// plus in-memory friend-visible presence derived from server activity.
/// </summary>
public sealed class SocialService
{
    private static readonly Regex AllowedNamePattern = new("^[\\p{L}\\p{N} _.-]+$", RegexOptions.Compiled);
    private readonly string databasePath;
    private readonly object presenceGate = new();
    private readonly Dictionary<Guid, PresenceEntry> presence = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Func<DateTime> utcClock;
    private readonly int maxFriends;
    private readonly int maxPendingRequests;

    /// <summary>
    /// Initializes a new instance of the <see cref="SocialService"/> class.
    /// </summary>
    /// <param name="databasePath">Server profile/social SQLite database path.</param>
    /// <param name="utcClock">Optional deterministic UTC clock.</param>
    /// <param name="maxFriends">Maximum friends per player (default 100).</param>
    /// <param name="maxPendingRequests">Maximum pending friend requests per player (default 50).</param>
    public SocialService(
        string databasePath,
        Func<DateTime>? utcClock = null,
        int maxFriends = 100,
        int maxPendingRequests = 50)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        this.databasePath = databasePath;
        this.utcClock = utcClock ?? (() => DateTime.UtcNow);
        this.maxFriends = Math.Max(1, maxFriends);
        this.maxPendingRequests = Math.Max(1, maxPendingRequests);
        var directory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <summary>Gets the SQLite database path.</summary>
    public string DatabasePath => this.databasePath;

    /// <summary>
    /// Creates a new server-local profile and issues a one-time-visible auth token.
    /// </summary>
    /// <param name="displayName">Display name (validated/sanitized).</param>
    /// <param name="avatar">Optional avatar id/url.</param>
    /// <param name="color">Optional color string.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Profile result with auth token.</returns>
    public async Task<SocialOperationResult> CreateProfileAsync(
        string displayName,
        string? avatar = null,
        string? color = null,
        CancellationToken cancellationToken = default)
    {
        var cleanedName = SanitizeDisplayName(displayName);
        if (cleanedName is null)
        {
            return new SocialOperationResult(false, ErrorCode: "invalid_name", Error: "Display name must be 1-32 valid characters.");
        }

        var profileId = Guid.NewGuid();
        var token = GenerateToken();
        var tokenHash = HashToken(token);
        var now = this.utcClock();
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            string friendTag;
            do
            {
                friendTag = this.GenerateFriendTag(connection, cleanedName);
                await using var exists = connection.CreateCommand();
                exists.CommandText = "SELECT 1 FROM profiles WHERE friend_tag = $tag COLLATE NOCASE";
                exists.Parameters.AddWithValue("$tag", friendTag);
                if (await exists.ExecuteScalarAsync(cancellationToken) is null)
                {
                    break;
                }
            }
            while (true);

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
                    INSERT INTO profiles (player_id, display_name, friend_tag, avatar, color, token_hash, created_at, last_login_at)
                    VALUES ($id, $name, $tag, $avatar, $color, $hash, $created, $last)";
                command.Parameters.AddWithValue("$id", profileId.ToString());
                command.Parameters.AddWithValue("$name", cleanedName);
                command.Parameters.AddWithValue("$tag", friendTag);
                command.Parameters.AddWithValue("$avatar", (object?)SanitizeOptional(avatar, 128) ?? DBNull.Value);
                command.Parameters.AddWithValue("$color", (object?)SanitizeOptional(color, 32) ?? DBNull.Value);
                command.Parameters.AddWithValue("$hash", tokenHash);
                command.Parameters.AddWithValue("$created", now.Ticks);
                command.Parameters.AddWithValue("$last", now.Ticks);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            var profile = new PlayerProfile(profileId, cleanedName, friendTag, SanitizeOptional(avatar, 128), SanitizeOptional(color, 32), now, now);
            return new SocialOperationResult(true, profile, token);
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return new SocialOperationResult(false, ErrorCode: "io", Error: ex.Message);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Validates a player id + auth token, updating last-login time.
    /// </summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="authToken">Plain auth token.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Profile result when valid.</returns>
    public async Task<SocialOperationResult> AuthenticateAsync(Guid playerId, string authToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(authToken))
        {
            return new SocialOperationResult(false, ErrorCode: "invalid_token", Error: "Auth token is required.");
        }

        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var profile = await ReadProfileAsync(connection, playerId, cancellationToken);
            if (profile is null)
            {
                return new SocialOperationResult(false, ErrorCode: "profile_not_found", Error: "Player profile was not found.");
            }

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT token_hash FROM profiles WHERE player_id = $id";
                command.Parameters.AddWithValue("$id", playerId.ToString());
                var storedHash = await command.ExecuteScalarAsync(cancellationToken) as string;
                if (storedHash is null || !CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(storedHash),
                        Encoding.UTF8.GetBytes(HashToken(authToken))))
                {
                    return new SocialOperationResult(false, ErrorCode: "invalid_token", Error: "Auth token is invalid.");
                }
            }

            var now = this.utcClock();
            await using (var update = connection.CreateCommand())
            {
                update.CommandText = "UPDATE profiles SET last_login_at = $last WHERE player_id = $id";
                update.Parameters.AddWithValue("$last", now.Ticks);
                update.Parameters.AddWithValue("$id", playerId.ToString());
                await update.ExecuteNonQueryAsync(cancellationToken);
            }

            return new SocialOperationResult(true, profile with { LastLoginUtc = now });
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return new SocialOperationResult(false, ErrorCode: "io", Error: ex.Message);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Rotates/revokes and reissues a player's auth token.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Profile result with new auth token.</returns>
    public async Task<SocialOperationResult> RotateTokenAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var token = GenerateToken();
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var profile = await ReadProfileAsync(connection, playerId, cancellationToken);
            if (profile is null)
            {
                return new SocialOperationResult(false, ErrorCode: "profile_not_found", Error: "Player profile was not found.");
            }

            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE profiles SET token_hash = $hash WHERE player_id = $id";
            command.Parameters.AddWithValue("$hash", HashToken(token));
            command.Parameters.AddWithValue("$id", playerId.ToString());
            await command.ExecuteNonQueryAsync(cancellationToken);
            return new SocialOperationResult(true, profile, token);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Gets a profile by player id.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Profile or null.</returns>
    public async Task<PlayerProfile?> GetProfileAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return null;
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            return await ReadProfileAsync(connection, playerId, cancellationToken);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Finds profiles by friend tag or display name fragment.</summary>
    /// <param name="query">Search query.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Matching profiles (max 25).</returns>
    public async Task<IReadOnlyList<PlayerProfile>> FindProfilesAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<PlayerProfile>();
        }

        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return Array.Empty<PlayerProfile>();
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var results = new List<PlayerProfile>();
            await using var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT player_id, display_name, friend_tag, avatar, color, created_at, last_login_at
                FROM profiles
                WHERE friend_tag LIKE $q COLLATE NOCASE OR display_name LIKE $q COLLATE NOCASE
                ORDER BY display_name COLLATE NOCASE LIMIT 25";
            command.Parameters.AddWithValue("$q", "%" + query.Trim().Replace("%", string.Empty).Replace("_", string.Empty) + "%");
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(ReadProfile(reader));
            }

            return results;
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Sends a friend request (auto-accepts if reverse request already pending).</summary>
    /// <param name="fromPlayerId">Requester id.</param>
    /// <param name="toPlayerId">Recipient id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Operation result.</returns>
    public async Task<SocialOperationResult> SendFriendRequestAsync(Guid fromPlayerId, Guid toPlayerId, CancellationToken cancellationToken = default)
    {
        if (fromPlayerId == toPlayerId)
        {
            return new SocialOperationResult(false, ErrorCode: "self_request", Error: "Cannot friend yourself.");
        }

        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            if (!await ProfileExistsAsync(connection, fromPlayerId, cancellationToken) || !await ProfileExistsAsync(connection, toPlayerId, cancellationToken))
            {
                return new SocialOperationResult(false, ErrorCode: "profile_not_found", Error: "Player profile was not found.");
            }

            if (await IsBlockedEitherWayAsync(connection, fromPlayerId, toPlayerId, cancellationToken))
            {
                return new SocialOperationResult(false, ErrorCode: "blocked", Error: "Friend request is blocked.");
            }

            if (await AreFriendsAsync(connection, fromPlayerId, toPlayerId, cancellationToken))
            {
                return new SocialOperationResult(false, ErrorCode: "already_friends", Error: "Players are already friends.");
            }

            var now = this.utcClock();
            if (await HasPendingRequestAsync(connection, fromPlayerId, toPlayerId, cancellationToken))
            {
                return new SocialOperationResult(false, ErrorCode: "request_pending", Error: "Friend request is already pending.");
            }

            if (await HasPendingRequestAsync(connection, toPlayerId, fromPlayerId, cancellationToken))
            {
                await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
                await InsertFriendshipAsync(connection, transaction, fromPlayerId, toPlayerId, now, cancellationToken);
                await DeleteRequestAsync(connection, transaction, toPlayerId, fromPlayerId, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new SocialOperationResult(true);
            }

            var pending = await CountPendingRequestsAsync(connection, fromPlayerId, cancellationToken);
            if (pending >= this.maxPendingRequests)
            {
                return new SocialOperationResult(false, ErrorCode: "request_cap", Error: "Friend request cap reached.");
            }

            await using (var insert = connection.CreateCommand())
            {
                insert.CommandText = "INSERT INTO friend_requests (from_id, to_id, created_at) VALUES ($from, $to, $created)";
                insert.Parameters.AddWithValue("$from", fromPlayerId.ToString());
                insert.Parameters.AddWithValue("$to", toPlayerId.ToString());
                insert.Parameters.AddWithValue("$created", now.Ticks);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            return new SocialOperationResult(true);
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return new SocialOperationResult(false, ErrorCode: "io", Error: ex.Message);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Accepts or declines a pending friend request.</summary>
    /// <param name="playerId">Recipient/responder id.</param>
    /// <param name="fromPlayerId">Requester id.</param>
    /// <param name="accept">Whether to accept.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Operation result.</returns>
    public async Task<SocialOperationResult> RespondToFriendRequestAsync(
        Guid playerId,
        Guid fromPlayerId,
        bool accept,
        CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            if (!await HasPendingRequestAsync(connection, fromPlayerId, playerId, cancellationToken))
            {
                return new SocialOperationResult(false, ErrorCode: "request_not_found", Error: "Pending friend request was not found.");
            }

            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            if (accept)
            {
                if (await IsBlockedEitherWayAsync(connection, fromPlayerId, playerId, cancellationToken))
                {
                    return new SocialOperationResult(false, ErrorCode: "blocked", Error: "Friend request is blocked.");
                }

                await InsertFriendshipAsync(connection, transaction, fromPlayerId, playerId, this.utcClock(), cancellationToken);
            }

            await DeleteRequestAsync(connection, transaction, fromPlayerId, playerId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new SocialOperationResult(true);
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return new SocialOperationResult(false, ErrorCode: "io", Error: ex.Message);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Removes a friendship symmetrically.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="friendId">Friend id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when a friendship row was removed.</returns>
    public async Task<bool> RemoveFriendAsync(Guid playerId, Guid friendId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return false;
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM friends WHERE (player_id = $a AND friend_id = $b) OR (player_id = $b AND friend_id = $a)";
            command.Parameters.AddWithValue("$a", playerId.ToString());
            command.Parameters.AddWithValue("$b", friendId.ToString());
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Lists a player's mutual friends.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Friend profiles sorted by name.</returns>
    public async Task<IReadOnlyList<PlayerProfile>> ListFriendsAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return Array.Empty<PlayerProfile>();
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var results = new List<PlayerProfile>();
            await using var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT p.player_id, p.display_name, p.friend_tag, p.avatar, p.color, p.created_at, p.last_login_at
                FROM friends f JOIN profiles p ON p.player_id = f.friend_id
                WHERE f.player_id = $id ORDER BY p.display_name COLLATE NOCASE";
            command.Parameters.AddWithValue("$id", playerId.ToString());
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(ReadProfile(reader));
            }

            return results;
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Lists pending friend requests involving a player (incoming and outgoing).</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Pending requests.</returns>
    public async Task<IReadOnlyList<FriendRequestInfo>> ListFriendRequestsAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return Array.Empty<FriendRequestInfo>();
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var results = new List<FriendRequestInfo>();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT from_id, to_id, created_at FROM friend_requests WHERE from_id = $id OR to_id = $id ORDER BY created_at";
            command.Parameters.AddWithValue("$id", playerId.ToString());
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new FriendRequestInfo(
                    Guid.Parse(reader.GetString(0)),
                    Guid.Parse(reader.GetString(1)),
                    new DateTime(reader.GetInt64(2), DateTimeKind.Utc)));
            }

            return results;
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Blocks another player, removing friendship and pending requests in both directions.</summary>
    /// <param name="playerId">Blocking player id.</param>
    /// <param name="targetId">Blocked player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Operation result.</returns>
    public async Task<SocialOperationResult> BlockPlayerAsync(Guid playerId, Guid targetId, CancellationToken cancellationToken = default)
    {
        if (playerId == targetId)
        {
            return new SocialOperationResult(false, ErrorCode: "self_block", Error: "Cannot block yourself.");
        }

        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            if (!await ProfileExistsAsync(connection, playerId, cancellationToken) || !await ProfileExistsAsync(connection, targetId, cancellationToken))
            {
                return new SocialOperationResult(false, ErrorCode: "profile_not_found", Error: "Player profile was not found.");
            }

            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await using (var insert = connection.CreateCommand())
            {
                insert.Transaction = transaction;
                insert.CommandText = "INSERT OR IGNORE INTO blocks (player_id, blocked_id, created_at) VALUES ($player, $target, $created)";
                insert.Parameters.AddWithValue("$player", playerId.ToString());
                insert.Parameters.AddWithValue("$target", targetId.ToString());
                insert.Parameters.AddWithValue("$created", this.utcClock().Ticks);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var cleanup = connection.CreateCommand())
            {
                cleanup.Transaction = transaction;
                cleanup.CommandText = @"
                    DELETE FROM friends WHERE (player_id = $a AND friend_id = $b) OR (player_id = $b AND friend_id = $a);
                    DELETE FROM friend_requests WHERE (from_id = $a AND to_id = $b) OR (from_id = $b AND to_id = $a);";
                cleanup.Parameters.AddWithValue("$a", playerId.ToString());
                cleanup.Parameters.AddWithValue("$b", targetId.ToString());
                await cleanup.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return new SocialOperationResult(true);
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return new SocialOperationResult(false, ErrorCode: "io", Error: ex.Message);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Removes a block relationship.</summary>
    /// <param name="playerId">Blocking player id.</param>
    /// <param name="targetId">Blocked player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when removed.</returns>
    public async Task<bool> UnblockPlayerAsync(Guid playerId, Guid targetId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return false;
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM blocks WHERE player_id = $player AND blocked_id = $target";
            command.Parameters.AddWithValue("$player", playerId.ToString());
            command.Parameters.AddWithValue("$target", targetId.ToString());
            return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Sets in-memory presence for a connected player.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="status">Presence status.</param>
    public void SetPresence(Guid playerId, PlayerPresence status)
    {
        lock (this.presenceGate)
        {
            this.presence[playerId] = new PresenceEntry(playerId, status, this.utcClock());
        }
    }

    /// <summary>Removes presence on disconnect.</summary>
    /// <param name="playerId">Player id.</param>
    public void ClearPresence(Guid playerId)
    {
        lock (this.presenceGate)
        {
            this.presence.Remove(playerId);
        }
    }

    /// <summary>
    /// Gets friend-visible presence entries for a player's friends (AppearOffline shown as Offline; only friends visible).
    /// </summary>
    /// <param name="playerId">Requesting player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Friend presence entries.</returns>
    public async Task<IReadOnlyList<PresenceEntry>> GetFriendPresencesAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var friends = await this.ListFriendsAsync(playerId, cancellationToken);
        lock (this.presenceGate)
        {
            return friends.Select(friend =>
            {
                if (!this.presence.TryGetValue(friend.PlayerId, out var entry))
                {
                    return new PresenceEntry(friend.PlayerId, PlayerPresence.Offline, this.utcClock());
                }

                var visible = entry.Status == PlayerPresence.AppearOffline ? PlayerPresence.Offline : entry.Status;
                return entry with { Status = visible };
            }).ToArray();
        }
    }

    private static string? SanitizeDisplayName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var trimmed = name.Trim();
        if (trimmed.Length is < 1 or > 32 || !AllowedNamePattern.IsMatch(trimmed))
        {
            return null;
        }

        return trimmed;
    }

    private static string? SanitizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var builder = new StringBuilder();
        foreach (var ch in value.Trim())
        {
            if (!char.IsControl(ch) && builder.Length < maxLength)
            {
                builder.Append(ch);
            }
        }

        return builder.Length == 0 ? null : builder.ToString();
    }

    private static string GenerateToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private string GenerateFriendTag(SqliteConnection connection, string displayName)
    {
        var prefix = new string(displayName.Where(char.IsLetterOrDigit).Take(12).ToArray()).ToLowerInvariant();
        if (string.IsNullOrEmpty(prefix))
        {
            prefix = "player";
        }

        var discriminator = RandomNumberGenerator.GetInt32(1000, 10000);
        return $"{prefix}#{discriminator}";
    }

    private static async Task<SqliteConnection> OpenAsync(string path, CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection($"Data Source={path};Mode=ReadWriteCreate");
        await connection.OpenAsync(cancellationToken);
        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;";
        await pragma.ExecuteNonQueryAsync(cancellationToken);
        return connection;
    }

    private static async Task EnsureSchemaAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS profiles (
                player_id TEXT PRIMARY KEY,
                display_name TEXT NOT NULL,
                friend_tag TEXT NOT NULL UNIQUE,
                avatar TEXT,
                color TEXT,
                token_hash TEXT NOT NULL,
                created_at INTEGER NOT NULL,
                last_login_at INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS friend_requests (
                from_id TEXT NOT NULL,
                to_id TEXT NOT NULL,
                created_at INTEGER NOT NULL,
                PRIMARY KEY (from_id, to_id)
            );
            CREATE TABLE IF NOT EXISTS friends (
                player_id TEXT NOT NULL,
                friend_id TEXT NOT NULL,
                created_at INTEGER NOT NULL,
                PRIMARY KEY (player_id, friend_id)
            );
            CREATE TABLE IF NOT EXISTS blocks (
                player_id TEXT NOT NULL,
                blocked_id TEXT NOT NULL,
                created_at INTEGER NOT NULL,
                PRIMARY KEY (player_id, blocked_id)
            );";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<PlayerProfile?> ReadProfileAsync(SqliteConnection connection, Guid playerId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT player_id, display_name, friend_tag, avatar, color, created_at, last_login_at
            FROM profiles WHERE player_id = $id";
        command.Parameters.AddWithValue("$id", playerId.ToString());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadProfile(reader) : null;
    }

    private static PlayerProfile ReadProfile(SqliteDataReader reader)
        => new(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            new DateTime(reader.GetInt64(5), DateTimeKind.Utc),
            new DateTime(reader.GetInt64(6), DateTimeKind.Utc));

    private static async Task<bool> ProfileExistsAsync(SqliteConnection connection, Guid playerId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM profiles WHERE player_id = $id";
        command.Parameters.AddWithValue("$id", playerId.ToString());
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static async Task<bool> HasPendingRequestAsync(SqliteConnection connection, Guid fromId, Guid toId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM friend_requests WHERE from_id = $from AND to_id = $to";
        command.Parameters.AddWithValue("$from", fromId.ToString());
        command.Parameters.AddWithValue("$to", toId.ToString());
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static async Task<int> CountPendingRequestsAsync(SqliteConnection connection, Guid playerId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM friend_requests WHERE from_id = $id";
        command.Parameters.AddWithValue("$id", playerId.ToString());
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken) ?? 0);
    }

    private static async Task<bool> AreFriendsAsync(SqliteConnection connection, Guid a, Guid b, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM friends WHERE player_id = $a AND friend_id = $b";
        command.Parameters.AddWithValue("$a", a.ToString());
        command.Parameters.AddWithValue("$b", b.ToString());
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static async Task<bool> IsBlockedEitherWayAsync(SqliteConnection connection, Guid a, Guid b, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM blocks WHERE (player_id = $a AND blocked_id = $b) OR (player_id = $b AND blocked_id = $a)";
        command.Parameters.AddWithValue("$a", a.ToString());
        command.Parameters.AddWithValue("$b", b.ToString());
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static async Task InsertFriendshipAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid a,
        Guid b,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
            INSERT OR IGNORE INTO friends (player_id, friend_id, created_at) VALUES ($a, $b, $created);
            INSERT OR IGNORE INTO friends (player_id, friend_id, created_at) VALUES ($b, $a, $created);";
        command.Parameters.AddWithValue("$a", a.ToString());
        command.Parameters.AddWithValue("$b", b.ToString());
        command.Parameters.AddWithValue("$created", now.Ticks);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task DeleteRequestAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid fromId,
        Guid toId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM friend_requests WHERE from_id = $from AND to_id = $to";
        command.Parameters.AddWithValue("$from", fromId.ToString());
        command.Parameters.AddWithValue("$to", toId.ToString());
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
