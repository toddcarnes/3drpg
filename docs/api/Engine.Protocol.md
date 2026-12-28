# Engine.Protocol API

[Back to Engine API Reference](README.md)

Generated from XML documentation in `Engine.Protocol.xml`. Do not edit by hand.

## Types

- [`AbandonQuestRequest`](#abandonquestrequest) - public sealed class
- [`AssignLobbyCharacterRequest`](#assignlobbycharacterrequest) - public sealed class
- [`AttuneInventoryItemRequest`](#attuneinventoryitemrequest) - public sealed class
- [`AuthenticateProfileRequest`](#authenticateprofilerequest) - public sealed class
- [`AutoSaveCompletedEvent`](#autosavecompletedevent) - public sealed class
- [`AutoSaveStartedEvent`](#autosavestartedevent) - public sealed class
- [`BlockPlayerMessage`](#blockplayermessage) - public sealed class
- [`CancelSharedTimeActionRequest`](#cancelsharedtimeactionrequest) - public sealed class
- [`CharacterCreatedMessage`](#charactercreatedmessage) - public sealed class
- [`CharacterRepairStepResponse`](#characterrepairstepresponse) - public sealed class
- [`ChooseDialogueOptionRequest`](#choosedialogueoptionrequest) - public sealed class
- [`CombatAttackRequest`](#combatattackrequest) - public sealed class
- [`CombatBonusActionRequest`](#combatbonusactionrequest) - public sealed class
- [`CombatCastSpellRequest`](#combatcastspellrequest) - public sealed class
- [`CombatEndTurnRequest`](#combatendturnrequest) - public sealed class
- [`CombatMoveRequest`](#combatmoverequest) - public sealed class
- [`CombatReactionRequest`](#combatreactionrequest) - public sealed class
- [`CombatReadyRequest`](#combatreadyrequest) - public sealed class
- [`CombatSpecialActionRequest`](#combatspecialactionrequest) - public sealed class
- [`ContentPackSummaryMessage`](#contentpacksummarymessage) - public sealed class
- [`CopyVaultCharacterRequest`](#copyvaultcharacterrequest) - public sealed class
- [`CreateLobbyRequest`](#createlobbyrequest) - public sealed class
- [`CreateProfileRequest`](#createprofilerequest) - public sealed class
- [`CreateProfileResponse`](#createprofileresponse) - public sealed class
- [`CreationCancelRequest`](#creationcancelrequest) - public sealed class
- [`CreationCancelledMessage`](#creationcancelledmessage) - public sealed class
- [`CreationChoiceRequest`](#creationchoicerequest) - public sealed class
- [`CreationErrorResponse`](#creationerrorresponse) - public sealed class
- [`CreationFinalizeRequest`](#creationfinalizerequest) - public sealed class
- [`CreationNameSuggestionsRequest`](#creationnamesuggestionsrequest) - public sealed class
- [`CreationNameSuggestionsResponse`](#creationnamesuggestionsresponse) - public sealed class
- [`CreationOptionMessage`](#creationoptionmessage) - public sealed class
- [`CreationPreviewMessage`](#creationpreviewmessage) - public sealed class
- [`CreationRollScoresRequest`](#creationrollscoresrequest) - public sealed class
- [`CreationRollScoresResponse`](#creationrollscoresresponse) - public sealed class
- [`CreationSelectionConfirmed`](#creationselectionconfirmed) - public sealed class
- [`CreationSkillPreviewMessage`](#creationskillpreviewmessage) - public sealed class
- [`CreationStartRequest`](#creationstartrequest) - public sealed class
- [`CreationStepResponse`](#creationstepresponse) - public sealed class
- [`CreationWeaponAttackMessage`](#creationweaponattackmessage) - public sealed class
- [`DeleteOrphanedSavesRequest`](#deleteorphanedsavesrequest) - public sealed class
- [`DeleteSaveRequest`](#deletesaverequest) - public sealed class
- [`DeleteVaultCharacterRequest`](#deletevaultcharacterrequest) - public sealed class
- [`DialogueChoiceMessage`](#dialoguechoicemessage) - public sealed class
- [`DialogueStateResponse`](#dialoguestateresponse) - public sealed class
- [`DismissActiveServiceRequest`](#dismissactiveservicerequest) - public sealed class
- [`DismissQuestRequest`](#dismissquestrequest) - public sealed class
- [`DropInventoryItemRequest`](#dropinventoryitemrequest) - public sealed class
- [`DuplicateSaveRequest`](#duplicatesaverequest) - public sealed class
- [`EndAttunementInventoryItemRequest`](#endattunementinventoryitemrequest) - public sealed class
- [`EquipInventoryItemRequest`](#equipinventoryitemrequest) - public sealed class
- [`ExplorationDisarmTrapRequest`](#explorationdisarmtraprequest) - public sealed class
- [`ExplorationDoorActionRequest`](#explorationdooractionrequest) - public sealed class
- [`ExplorationHideRequest`](#explorationhiderequest) - public sealed class
- [`ExplorationMoveRequest`](#explorationmoverequest) - public sealed class
- [`ExplorationPickpocketRequest`](#explorationpickpocketrequest) - public sealed class
- [`ExplorationRecoverStableRequest`](#explorationrecoverstablerequest) - public sealed class
- [`ExplorationRestRequest`](#explorationrestrequest) - public sealed class
- [`ExplorationSearchRequest`](#explorationsearchrequest) - public sealed class
- [`ExplorationTravelRequest`](#explorationtravelrequest) - public sealed class
- [`ExportProceduralWorldIssue`](#exportproceduralworldissue) - public sealed class
- [`ExportProceduralWorldRequest`](#exportproceduralworldrequest) - public sealed class
- [`ExportProceduralWorldResponse`](#exportproceduralworldresponse) - public sealed class
- [`ExtractFromContainerRequest`](#extractfromcontainerrequest) - public sealed class
- [`FactionStandingMessage`](#factionstandingmessage) - public sealed class
- [`FactionsAndBountyResponse`](#factionsandbountyresponse) - public sealed class
- [`FrameTooLargeException`](#frametoolargeexception) - public sealed class
- [`FriendListUpdatedEvent`](#friendlistupdatedevent) - public sealed class
- [`FriendProfileMessage`](#friendprofilemessage) - public sealed class
- [`FriendRequestReceivedEvent`](#friendrequestreceivedevent) - public sealed class
- [`GameActionResponse`](#gameactionresponse) - public sealed class
- [`GameActiveEffectMessage`](#gameactiveeffectmessage) - public sealed class
- [`GameActiveServiceMessage`](#gameactiveservicemessage) - public sealed class
- [`GameCharacterDetailResponse`](#gamecharacterdetailresponse) - public sealed class
- [`GameCharacterManagementResponse`](#gamecharactermanagementresponse) - public sealed class
- [`GameChatChannel`](#gamechatchannel) - enum
- [`GameChatHistoryResponse`](#gamechathistoryresponse) - public sealed class
- [`GameChatMessageEvent`](#gamechatmessageevent) - public sealed class
- [`GameChatRequest`](#gamechatrequest) - public sealed class
- [`GameClassFeatureMessage`](#gameclassfeaturemessage) - public sealed class
- [`GameCombatSnapshotMessage`](#gamecombatsnapshotmessage) - public sealed class
- [`GameCombatantSnapshotMessage`](#gamecombatantsnapshotmessage) - public sealed class
- [`GameDoorSnapshotMessage`](#gamedoorsnapshotmessage) - public sealed class
- [`GameEquippedItemMessage`](#gameequippeditemmessage) - public sealed class
- [`GameFeatureSummaryMessage`](#gamefeaturesummarymessage) - public sealed class
- [`GameInventoryActionResponse`](#gameinventoryactionresponse) - public sealed class
- [`GameInventoryEntryMessage`](#gameinventoryentrymessage) - public sealed class
- [`GameItemDetailMessage`](#gameitemdetailmessage) - public sealed class
- [`GameLootDropMessage`](#gamelootdropmessage) - public sealed class
- [`GameOptionActionMessage`](#gameoptionactionmessage) - public sealed class
- [`GamePartyMemberSnapshotMessage`](#gamepartymembersnapshotmessage) - public sealed class
- [`GamePendingReactionMessage`](#gamependingreactionmessage) - public sealed class
- [`GamePendingSharedTimeActionMessage`](#gamependingsharedtimeactionmessage) - public sealed class
- [`GamePendingSharedTimeVoterMessage`](#gamependingsharedtimevotermessage) - public sealed class
- [`GamePresenceStatus`](#gamepresencestatus) - enum
- [`GamePresenceUpdatedEvent`](#gamepresenceupdatedevent) - public sealed class
- [`GameReadiedActionMessage`](#gamereadiedactionmessage) - public sealed class
- [`GameRestStatusMessage`](#gamereststatusmessage) - public sealed class
- [`GameRestSwapGroupMessage`](#gamerestswapgroupmessage) - public sealed class
- [`GameRestSwapOptionMessage`](#gamerestswapoptionmessage) - public sealed class
- [`GameRestoredEvent`](#gamerestoredevent) - public sealed class
- [`GameRuleVariantsMessage`](#gamerulevariantsmessage) - public sealed class
- [`GameSceneLightMessage`](#gamescenelightmessage) - public sealed class
- [`GameSessionParticipantMessage`](#gamesessionparticipantmessage) - public sealed class
- [`GameSnapshotResponse`](#gamesnapshotresponse) - public sealed class
- [`GameSpellOptionMessage`](#gamespelloptionmessage) - public sealed class
- [`GameTrackedQuestMessage`](#gametrackedquestmessage) - public sealed class
- [`GameTrapSnapshotMessage`](#gametrapsnapshotmessage) - public sealed class
- [`GameViewMode`](#gameviewmode) - enum
- [`GameWeaponMasteryOptionMessage`](#gameweaponmasteryoptionmessage) - public sealed class
- [`GetCharacterDetailRequest`](#getcharacterdetailrequest) - public sealed class
- [`GetFactionsAndBountyRequest`](#getfactionsandbountyrequest) - public sealed class
- [`GetGameChatRequest`](#getgamechatrequest) - public sealed class
- [`GetGameSnapshotRequest`](#getgamesnapshotrequest) - public sealed class
- [`GetLevelUpOptionsRequest`](#getlevelupoptionsrequest) - public sealed class
- [`GetLobbyStateRequest`](#getlobbystaterequest) - public sealed class
- [`GetMerchantInventoryRequest`](#getmerchantinventoryrequest) - public sealed class
- [`GetOverlandMapRequest`](#getoverlandmaprequest) - public sealed class
- [`GetPickpocketOptionsRequest`](#getpickpocketoptionsrequest) - public sealed class
- [`GetQuestJournalRequest`](#getquestjournalrequest) - public sealed class
- [`GetRunDiagnosticsRequest`](#getrundiagnosticsrequest) - public sealed class
- [`GetVaultCharacterRequest`](#getvaultcharacterrequest) - public sealed class
- [`HandshakeCodec`](#handshakecodec) - public static class
- [`HandshakeDecodeResult`](#handshakedecoderesult) - public sealed class
- [`HandshakeDecodeStatus`](#handshakedecodestatus) - enum
- [`HandshakeErrorCodes`](#handshakeerrorcodes) - public static class
- [`HandshakeHello`](#handshakehello) - public sealed class
- [`HandshakeMessage`](#handshakemessage) - public abstract class
- [`HandshakeProtocol`](#handshakeprotocol) - public static class
- [`HandshakeRejected`](#handshakerejected) - public sealed class
- [`HandshakeWelcome`](#handshakewelcome) - public sealed class
- [`ImportContentPackRequest`](#importcontentpackrequest) - public sealed class
- [`ImportContentPackResponse`](#importcontentpackresponse) - public sealed class
- [`ImportVaultCharacterRequest`](#importvaultcharacterrequest) - public sealed class
- [`ImportVaultCharacterResponse`](#importvaultcharacterresponse) - public sealed class
- [`InsertIntoContainerRequest`](#insertintocontainerrequest) - public sealed class
- [`InviteToLobbyRequest`](#invitetolobbyrequest) - public sealed class
- [`JoinLobbyRequest`](#joinlobbyrequest) - public sealed class
- [`JurisdictionStatusMessage`](#jurisdictionstatusmessage) - public sealed class
- [`KickLobbyMemberRequest`](#kicklobbymemberrequest) - public sealed class
- [`LeaveGameRequest`](#leavegamerequest) - public sealed class
- [`LeaveGameResponse`](#leavegameresponse) - public sealed class
- [`LeaveLobbyRequest`](#leavelobbyrequest) - public sealed class
- [`LevelUpAbilityOptionMessage`](#levelupabilityoptionmessage) - public sealed class
- [`LevelUpCharacterRequest`](#levelupcharacterrequest) - public sealed class
- [`LevelUpChoiceGroupMessage`](#levelupchoicegroupmessage) - public sealed class
- [`LevelUpChoiceKind`](#levelupchoicekind) - enum
- [`LevelUpChoiceOptionMessage`](#levelupchoiceoptionmessage) - public sealed class
- [`LevelUpChosenFeatureMessage`](#levelupchosenfeaturemessage) - public sealed class
- [`LevelUpOptionsResponse`](#levelupoptionsresponse) - public sealed class
- [`LevelUpPreviewMessage`](#leveluppreviewmessage) - public sealed class
- [`LevelUpPreviewResponse`](#leveluppreviewresponse) - public sealed class
- [`LevelUpSelectionMessage`](#levelupselectionmessage) - public sealed class
- [`LevelUpValidationErrorMessage`](#levelupvalidationerrormessage) - public sealed class
- [`ListContentPacksRequest`](#listcontentpacksrequest) - public sealed class
- [`ListContentPacksResponse`](#listcontentpacksresponse) - public sealed class
- [`ListFriendsRequest`](#listfriendsrequest) - public sealed class
- [`ListOrphanedSavesRequest`](#listorphanedsavesrequest) - public sealed class
- [`ListPendingFriendRequestsRequest`](#listpendingfriendrequestsrequest) - public sealed class
- [`ListPublicLobbiesRequest`](#listpubliclobbiesrequest) - public sealed class
- [`ListRecoverableVaultCharactersRequest`](#listrecoverablevaultcharactersrequest) - public sealed class
- [`ListRecoverableVaultCharactersResponse`](#listrecoverablevaultcharactersresponse) - public sealed class
- [`ListSavesRequest`](#listsavesrequest) - public sealed class
- [`ListVaultCharactersRequest`](#listvaultcharactersrequest) - public sealed class
- [`LoadGameRequest`](#loadgamerequest) - public sealed class
- [`LobbyChatMessageEvent`](#lobbychatmessageevent) - public sealed class
- [`LobbyChatRequest`](#lobbychatrequest) - public sealed class
- [`LobbyClosedEvent`](#lobbyclosedevent) - public sealed class
- [`LobbyErrorEvent`](#lobbyerrorevent) - public sealed class
- [`LobbyMemberMessage`](#lobbymembermessage) - public sealed class
- [`LobbySettingsMessage`](#lobbysettingsmessage) - public sealed class
- [`LobbyStartedEvent`](#lobbystartedevent) - public sealed class
- [`LobbyStateMessage`](#lobbystatemessage) - public sealed class
- [`LobbyStateUpdatedEvent`](#lobbystateupdatedevent) - public sealed class
- [`MerchantBuybackItemMessage`](#merchantbuybackitemmessage) - public sealed class
- [`MerchantInventoryResponse`](#merchantinventoryresponse) - public sealed class
- [`MerchantRecipeMessage`](#merchantrecipemessage) - public sealed class
- [`MerchantSellableItemMessage`](#merchantsellableitemmessage) - public sealed class
- [`MerchantServiceMessage`](#merchantservicemessage) - public sealed class
- [`MerchantStockItemMessage`](#merchantstockitemmessage) - public sealed class
- [`MerchantTradeRequest`](#merchanttraderequest) - public sealed class
- [`MessageFraming`](#messageframing) - public static class
- [`OrphanedSavesResponse`](#orphanedsavesresponse) - public sealed class
- [`OverlandAbandonTravelRequest`](#overlandabandontravelrequest) - public sealed class
- [`OverlandActionResponse`](#overlandactionresponse) - public sealed class
- [`OverlandContinueTravelRequest`](#overlandcontinuetravelrequest) - public sealed class
- [`OverlandCoordinateMessage`](#overlandcoordinatemessage) - public sealed class
- [`OverlandDropInRequest`](#overlanddropinrequest) - public sealed class
- [`OverlandEncounterGroupMessage`](#overlandencountergroupmessage) - public sealed class
- [`OverlandEnterSiteRequest`](#overlandentersiterequest) - public sealed class
- [`OverlandEventMessage`](#overlandeventmessage) - public sealed class
- [`OverlandExploreRequest`](#overlandexplorerequest) - public sealed class
- [`OverlandLeaveToOverlandRequest`](#overlandleavetooverlandrequest) - public sealed class
- [`OverlandMapResponse`](#overlandmapresponse) - public sealed class
- [`OverlandMapSnapshotMessage`](#overlandmapsnapshotmessage) - public sealed class
- [`OverlandPacePreviewMessage`](#overlandpacepreviewmessage) - public sealed class
- [`OverlandRouteMessage`](#overlandroutemessage) - public sealed class
- [`OverlandSiteMessage`](#overlandsitemessage) - public sealed class
- [`OverlandTileMessage`](#overlandtilemessage) - public sealed class
- [`OverlandTravelPace`](#overlandtravelpace) - enum
- [`OverlandTravelPreviewRequest`](#overlandtravelpreviewrequest) - public sealed class
- [`OverlandTravelPreviewResponse`](#overlandtravelpreviewresponse) - public sealed class
- [`OverlandTravelRequest`](#overlandtravelrequest) - public sealed class
- [`PartyUpdatedMessage`](#partyupdatedmessage) - public sealed class
- [`PendingFriendRequestMessage`](#pendingfriendrequestmessage) - public sealed class
- [`PendingFriendRequestsResponse`](#pendingfriendrequestsresponse) - public sealed class
- [`PendingTravelMessage`](#pendingtravelmessage) - public sealed class
- [`PickpocketActionResponse`](#pickpocketactionresponse) - public sealed class
- [`PickpocketItemMessage`](#pickpocketitemmessage) - public sealed class
- [`PickpocketOptionsResponse`](#pickpocketoptionsresponse) - public sealed class
- [`PickpocketTargetMessage`](#pickpockettargetmessage) - public sealed class
- [`PickupLootRequest`](#pickuplootrequest) - public sealed class
- [`PingRequest`](#pingrequest) - public sealed class
- [`PingResponse`](#pingresponse) - public sealed class
- [`PrepareSpellsRequest`](#preparespellsrequest) - public sealed class
- [`PresenceUpdatedEvent`](#presenceupdatedevent) - public sealed class
- [`PreviewCreationRequest`](#previewcreationrequest) - public sealed class
- [`PreviewCreationResponse`](#previewcreationresponse) - public sealed class
- [`PreviewLevelUpRequest`](#previewleveluprequest) - public sealed class
- [`PreviewProceduralWorldRequest`](#previewproceduralworldrequest) - public sealed class
- [`PreviewProceduralWorldResponse`](#previewproceduralworldresponse) - public sealed class
- [`ProfileAuthenticatedResponse`](#profileauthenticatedresponse) - public sealed class
- [`ProfileSearchResponse`](#profilesearchresponse) - public sealed class
- [`ProfileSearchResultMessage`](#profilesearchresultmessage) - public sealed class
- [`ProtocolAppVersion`](#protocolappversion) - public static class
- [`ProtocolEnumContract`](#protocolenumcontract) - public sealed class
- [`ProtocolEnumValue`](#protocolenumvalue) - public sealed record
- [`ProtocolHandshakeException`](#protocolhandshakeexception) - public sealed class
- [`ProtocolPacketCodec`](#protocolpacketcodec) - public static class
- [`ProtocolSchema`](#protocolschema) - public static class
- [`ProtocolVersion`](#protocolversion) - public static class
- [`PublicLobbyListResponse`](#publiclobbylistresponse) - public sealed class
- [`PublicLobbySummaryMessage`](#publiclobbysummarymessage) - public sealed class
- [`QuestJournalEntryMessage`](#questjournalentrymessage) - public sealed class
- [`QuestJournalResponse`](#questjournalresponse) - public sealed class
- [`QuestLocationMessage`](#questlocationmessage) - public sealed class
- [`QuestObjectiveMessage`](#questobjectivemessage) - public sealed class
- [`RecoverVaultCharacterRequest`](#recovervaultcharacterrequest) - public sealed class
- [`RecoverableVaultCharacterMessage`](#recoverablevaultcharactermessage) - public sealed class
- [`RemoveFriendMessage`](#removefriendmessage) - public sealed class
- [`RenameSaveRequest`](#renamesaverequest) - public sealed class
- [`RespondFriendRequestMessage`](#respondfriendrequestmessage) - public sealed class
- [`RestCharacterChoiceMessage`](#restcharacterchoicemessage) - public sealed class
- [`RunDiagnosticsResponse`](#rundiagnosticsresponse) - public sealed class
- [`SaveCompletedEvent`](#savecompletedevent) - public sealed class
- [`SaveFailedEvent`](#savefailedevent) - public sealed class
- [`SaveGameRequest`](#savegamerequest) - public sealed class
- [`SaveGenerationMessage`](#savegenerationmessage) - public sealed class
- [`SaveListResponse`](#savelistresponse) - public sealed class
- [`SaveSlotMessage`](#saveslotmessage) - public sealed class
- [`SaveSlotOperationResponse`](#saveslotoperationresponse) - public sealed class
- [`SceneDepthHintSnapshotMessage`](#scenedepthhintsnapshotmessage) - public sealed class
- [`SceneExitSnapshotMessage`](#sceneexitsnapshotmessage) - public sealed class
- [`SceneLayerSnapshotMessage`](#scenelayersnapshotmessage) - public sealed class
- [`SceneMerchantSnapshotMessage`](#scenemerchantsnapshotmessage) - public sealed class
- [`SceneNpcSnapshotMessage`](#scenenpcsnapshotmessage) - public sealed class
- [`SceneProjectionMode`](#sceneprojectionmode) - enum
- [`SceneVerticalConnectorSnapshotMessage`](#sceneverticalconnectorsnapshotmessage) - public sealed class
- [`SearchProfilesRequest`](#searchprofilesrequest) - public sealed class
- [`SendFriendRequestMessage`](#sendfriendrequestmessage) - public sealed class
- [`SetFollowTargetRequest`](#setfollowtargetrequest) - public sealed class
- [`SetLobbyReadyRequest`](#setlobbyreadyrequest) - public sealed class
- [`SetLobbyRoleRequest`](#setlobbyrolerequest) - public sealed class
- [`SetPresenceRequest`](#setpresencerequest) - public sealed class
- [`SetTrackedQuestRequest`](#settrackedquestrequest) - public sealed class
- [`StartCharacterRepairRequest`](#startcharacterrepairrequest) - public sealed class
- [`StartDialogueRequest`](#startdialoguerequest) - public sealed class
- [`StartLobbyRequest`](#startlobbyrequest) - public sealed class
- [`StartingSiteOptionMessage`](#startingsiteoptionmessage) - public sealed class
- [`SubmitCharacterRepairChoiceRequest`](#submitcharacterrepairchoicerequest) - public sealed class
- [`SyncVaultCharacterRequest`](#syncvaultcharacterrequest) - public sealed class
- [`TagSaveRequest`](#tagsaverequest) - public sealed class
- [`TransferLobbyHostRequest`](#transferlobbyhostrequest) - public sealed class
- [`UnequipInventoryItemRequest`](#unequipinventoryitemrequest) - public sealed class
- [`UninstallContentPackRequest`](#uninstallcontentpackrequest) - public sealed class
- [`UninstallContentPackResponse`](#uninstallcontentpackresponse) - public sealed class
- [`UpdateDisplayNameRequest`](#updatedisplaynamerequest) - public sealed class
- [`UpdateDisplayNameResponse`](#updatedisplaynameresponse) - public sealed class
- [`UpdateLobbySettingsRequest`](#updatelobbysettingsrequest) - public sealed class
- [`UseCharacterOptionRequest`](#usecharacteroptionrequest) - public sealed class
- [`UseClassFeatureRequest`](#useclassfeaturerequest) - public sealed class
- [`UseItemRequest`](#useitemrequest) - public sealed class
- [`UseToolRequest`](#usetoolrequest) - public sealed class
- [`ValidateLoadOrderRequest`](#validateloadorderrequest) - public sealed class
- [`ValidateLoadOrderResponse`](#validateloadorderresponse) - public sealed class
- [`VaultCharacterCopiedEvent`](#vaultcharactercopiedevent) - public sealed class
- [`VaultCharacterDeletedEvent`](#vaultcharacterdeletedevent) - public sealed class
- [`VaultCharacterRecoveredEvent`](#vaultcharacterrecoveredevent) - public sealed class
- [`VaultCharacterSummaryMessage`](#vaultcharactersummarymessage) - public sealed class
- [`VaultCharacterSyncedEvent`](#vaultcharactersyncedevent) - public sealed class
- [`VaultListResponse`](#vaultlistresponse) - public sealed class
- [`VoteSharedTimeActionRequest`](#votesharedtimeactionrequest) - public sealed class
- [`WireMessage`](#wiremessage) - public sealed class
- [`WorldCreationSettingsMessage`](#worldcreationsettingsmessage) - public sealed class
- [`WorldGenerationOptionsMessage`](#worldgenerationoptionsmessage) - public sealed class
- [`WorldgenPresetMessage`](#worldgenpresetmessage) - public sealed class

## `AbandonQuestRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to abandon an active quest and revoke acceptance-time reputation rewards.

### Constructors

#### `public AbandonQuestRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string QuestId { get; set; }`

Gets or sets quest id to abandon.

## `AssignLobbyCharacterRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request assigning/staging a character for a Player in a lobby.

### Constructors

#### `public AssignLobbyCharacterRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets character id (or null to clear).

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets acting member id.

#### `public Guid TargetPlayerId { get; set; }`

Gets or sets target Player member id.

## `AttuneInventoryItemRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request attuning to an inventory item through a focused Short Rest.

### Constructors

#### `public AttuneInventoryItemRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id.

#### `public string EntryId { get; set; }`

Gets or sets inventory entry id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `AuthenticateProfileRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request authenticating a player profile with username and password.

### Constructors

#### `public AuthenticateProfileRequest()`

### Properties

#### `public string Password { get; set; }`

Gets or sets password.

#### `public string Username { get; set; }`

Gets or sets login username.

## `AutoSaveCompletedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server event indicating an autosave completed.

### Constructors

#### `public AutoSaveCompletedEvent()`

### Properties

#### `public string SaveId { get; set; }`

Gets or sets save id.

#### `public long UpdatedAtTicks { get; set; }`

Gets or sets update UTC ticks.

## `AutoSaveStartedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server event indicating an autosave is starting.

### Constructors

#### `public AutoSaveStartedEvent()`

### Properties

#### `public string SaveId { get; set; }`

Gets or sets save id.

## `BlockPlayerMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request blocking a player.

### Constructors

#### `public BlockPlayerMessage()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public Guid TargetPlayerId { get; set; }`

Gets or sets target player id.

## `CancelSharedTimeActionRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request cancelling a pending shared-time action (initiator only).

### Constructors

#### `public CancelSharedTimeActionRequest()`

### Properties

#### `public Guid ActionId { get; set; }`

Gets or sets pending action id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `CharacterCreatedMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response carrying a completed level-1 character sheet summary.

### Constructors

#### `public CharacterCreatedMessage()`

### Properties

#### `public Dictionary<string, int> AbilityScores { get; set; }`

Gets or sets final ability scores keyed by ability name.

#### `public int ArmorClass { get; set; }`

Gets or sets Armor Class.

#### `public string BackgroundId { get; set; }`

Gets or sets background id.

#### `public string[]? Cantrips { get; set; }`

Gets or sets cantrips.

#### `public Guid CharacterId { get; set; }`

Gets or sets character id.

#### `public string ClassId { get; set; }`

Gets or sets class id.

#### `public long CurrencyCopper { get; set; }`

Gets or sets total currency in copper pieces.

#### `public int CurrentHp { get; set; }`

Gets or sets current HP.

#### `public string[] EquipmentItemIds { get; set; }`

Gets or sets equipment item ids.

#### `public string[] FeatIds { get; set; }`

Gets or sets chosen feat ids.

#### `public string[] FeatureIds { get; set; }`

Gets or sets unlocked feature ids.

#### `public int HitDie { get; set; }`

Gets or sets class Hit Die size.

#### `public int Initiative { get; set; }`

Gets or sets initiative modifier.

#### `public int Level { get; set; }`

Gets or sets character level.

#### `public string? LineageId { get; set; }`

Gets or sets optional lineage id.

#### `public int MaxHp { get; set; }`

Gets or sets maximum HP.

#### `public string Name { get; set; }`

Gets or sets character name.

#### `public Guid OwnerId { get; set; }`

Gets or sets owner player id.

#### `public string[]? PreparedSpells { get; set; }`

Gets or sets prepared spells.

#### `public int ProficiencyBonus { get; set; }`

Gets or sets proficiency bonus.

#### `public string SpeciesId { get; set; }`

Gets or sets species id.

#### `public int? SpellAttackBonus { get; set; }`

Gets or sets spell attack bonus for casters.

#### `public int? SpellSaveDC { get; set; }`

Gets or sets spell save DC for casters.

#### `public Dictionary<int, int>? SpellSlots { get; set; }`

Gets or sets spell slots by spell level.

#### `public string[]? Spellbook { get; set; }`

Gets or sets spellbook spells.

#### `public string[] TraitIds { get; set; }`

Gets or sets species/lineage trait ids.

## `CharacterRepairStepResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response describing either the next required repair choice or repair completion.

### Constructors

#### `public CharacterRepairStepResponse()`

### Properties

#### `public string[] AutoAppliedSummaries { get; set; }`

Gets or sets summaries of deterministic grants automatically restored.

#### `public string CharacterName { get; set; }`

Gets or sets character name.

#### `public string? ChoiceKey { get; set; }`

Gets or sets current choice key when not yet complete.

#### `public string? ChoiceKind { get; set; }`

Gets or sets current choice kind.

#### `public string? ChoiceTitle { get; set; }`

Gets or sets current choice title.

#### `public bool IsComplete { get; set; }`

Gets or sets whether repair is complete and saved.

#### `public int MaxSelections { get; set; }`

Gets or sets maximum selections allowed.

#### `public int MinSelections { get; set; }`

Gets or sets minimum selections required.

#### `public CreationOptionMessage[] Options { get; set; }`

Gets or sets selectable options for the current missing choice.

#### `public string? Prompt { get; set; }`

Gets or sets client-facing prompt text.

#### `public int RemainingChoices { get; set; }`

Gets or sets remaining missing choice count including the current one.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets Vault character id.

## `ChooseDialogueOptionRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to choose an option in the currently active dialogue.

### Constructors

#### `public ChooseDialogueOptionRequest()`

### Properties

#### `public string ChoiceId { get; set; }`

Gets or sets choice id.

#### `public string DialogueId { get; set; }`

Gets or sets dialogue id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `CombatAttackRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request making a basic weapon/unarmed attack with the current combat actor.

### Constructors

#### `public CombatAttackRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string[]? OnHitOptions { get; set; }`

Gets or sets optional triggered option ids used on a hit (for example eldritch-smite or lifedrinker).

#### `public string? OptionDamageType { get; set; }`

Gets or sets optional damage type choice for an on-hit option or pact weapon attack.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public Guid TargetId { get; set; }`

Gets or sets target combatant id.

## `CombatBonusActionRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request a character bonus-action ability during combat.

### Constructors

#### `public CombatBonusActionRequest()`

### Properties

#### `public string Action { get; set; }`

Gets or sets bonus action id (second-wind, cunning-dash, cunning-disengage, offhand-attack, ...).

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public Guid? TargetId { get; set; }`

Gets or sets optional target combatant id for target-requiring bonus actions (offhand-attack).

## `CombatCastSpellRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request casting a spell during combat.

### Constructors

#### `public CombatCastSpellRequest()`

### Properties

#### `public string? CastSourceId { get; set; }`

Gets or sets optional explicit spell cast source id (free cast source key).

#### `public int? CastSourceKind { get; set; }`

Gets or sets optional explicit spell cast source kind int value (SpellCastSourceKind).

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string? MetamagicDamageType { get; set; }`

Gets or sets optional Transmuted Spell replacement damage type.

#### `public string[]? MetamagicOptions { get; set; }`

Gets or sets optional chosen Metamagic option ids.

#### `public Guid? MetamagicTargetId { get; set; }`

Gets or sets optional Heightened Spell target combatant id.

#### `public int? OriginX { get; set; }`

Gets or sets optional spell area origin or direction cell x.

#### `public int? OriginY { get; set; }`

Gets or sets optional spell area origin or direction cell y.

#### `public int? OriginZ { get; set; }`

Gets or sets optional spell area origin or direction cell z.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int? SlotLevel { get; set; }`

Gets or sets optional spell slot level override.

#### `public string SpellId { get; set; }`

Gets or sets spell content id.

#### `public string? SummonFormId { get; set; }`

Gets or sets optional familiar form id when casting Find Familiar.

#### `public Guid? TargetId { get; set; }`

Gets or sets optional target combatant id.

#### `public Guid[]? TargetIds { get; set; }`

Gets or sets optional multiple target combatant ids for area/multi-target spells.

#### `public bool UseFeatureCast { get; set; }`

Gets or sets whether to prefer a class-feature cast source (innate/at-will/free cast) without a slot.

## `CombatEndTurnRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request ending the current combat actor's turn.

### Constructors

#### `public CombatEndTurnRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `CombatMoveRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request moving the current combat actor one or more grid steps.

### Constructors

#### `public CombatMoveRequest()`

### Properties

#### `public int Dx { get; set; }`

Gets or sets grid x delta.

#### `public int Dy { get; set; }`

Gets or sets grid y delta.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `CombatReactionRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request accepting or passing the current pending reaction window.

### Constructors

#### `public CombatReactionRequest()`

### Properties

#### `public bool Accept { get; set; }`

Gets or sets whether the reactor accepts the reaction.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PendingReactionId { get; set; }`

Gets or sets pending reaction window id.

#### `public Guid PlayerId { get; set; }`

Gets or sets responding player id.

## `CombatReadyRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request taking the Ready action with a structured trigger and fixed payload.

### Constructors

#### `public CombatReadyRequest()`

### Properties

#### `public int? DestinationX { get; set; }`

Gets or sets optional payload movement destination x.

#### `public int? DestinationY { get; set; }`

Gets or sets optional payload movement destination y.

#### `public int? DestinationZ { get; set; }`

Gets or sets optional payload movement destination z.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string? ObjectId { get; set; }`

Gets or sets optional payload object id.

#### `public int? OriginX { get; set; }`

Gets or sets optional payload spell area origin/direction x.

#### `public int? OriginY { get; set; }`

Gets or sets optional payload spell area origin/direction y.

#### `public int? OriginZ { get; set; }`

Gets or sets optional payload spell area origin/direction z.

#### `public int PayloadKind { get; set; }`

Gets or sets readied payload action kind int value (CombatActionKind).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string? SkillId { get; set; }`

Gets or sets optional payload skill id.

#### `public int? SlotLevel { get; set; }`

Gets or sets optional payload spell slot level.

#### `public string? SpellId { get; set; }`

Gets or sets optional payload spell id.

#### `public Guid? TargetId { get; set; }`

Gets or sets optional payload target combatant id.

#### `public Guid[]? TargetIds { get; set; }`

Gets or sets optional payload multiple target ids.

#### `public int TriggerAttackOutcome { get; set; }`

Gets or sets attack outcome filter int value (CombatAttackOutcome).

#### `public string? TriggerConditionId { get; set; }`

Gets or sets optional condition id for condition-applied triggers.

#### `public int TriggerKind { get; set; }`

Gets or sets trigger kind int value (CombatTriggerKind).

#### `public int? TriggerRangeFeet { get; set; }`

Gets or sets range in feet for entered/left-range triggers.

#### `public int TriggerSubject { get; set; }`

Gets or sets trigger subject filter int value (CombatTriggerSubject).

#### `public Guid? TriggerSubjectId { get; set; }`

Gets or sets specific trigger subject id when TriggerSubject is Specific.

## `CombatSpecialActionRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request a standard combat action other than basic attack/move.

### Constructors

#### `public CombatSpecialActionRequest()`

### Properties

#### `public string Action { get; set; }`

Gets or sets action: dash, dodge, disengage, help, shove, grapple, hide, search, study, or utilize.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string? ObjectId { get; set; }`

Gets or sets optional scene object id for utilize (door:<id>, trap:<id>, loot:<id>).

#### `public string? Operation { get; set; }`

Gets or sets optional utilize operation (open, close, pick, disarm, pickup).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string? SkillId { get; set; }`

Gets or sets optional skill id for search/study.

#### `public Guid? TargetId { get; set; }`

Gets or sets optional target combatant id (help/shove/grapple/study).

## `ContentPackSummaryMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Summary metadata for an installed Content Pack (Base, Campaign, or Mod).

### Constructors

#### `public ContentPackSummaryMessage()`

### Properties

#### `public bool AllowVaultImport { get; set; }`

Gets or sets whether Character Vault import is allowed.

#### `public string? Author { get; set; }`

Gets or sets optional author.

#### `public string[] CompatibleWorldModes { get; set; }`

Gets or sets compatible world modes when Kind == "mod" (empty means unrestricted).

#### `public string ContentHash { get; set; }`

Gets or sets computed SHA-256 content hash.

#### `public string[] DependencyIds { get; set; }`

Gets or sets dependency pack ids.

#### `public string Description { get; set; }`

Gets or sets description.

#### `public string Id { get; set; }`

Gets or sets pack id.

#### `public string? InitialWorldStateId { get; set; }`

Gets or sets campaign initial world state id.

#### `public bool IsBuiltIn { get; set; }`

Gets or sets whether this pack is built-in.

#### `public bool IsCompiled { get; set; }`

Gets or sets whether this pack has compiled MessagePack data.

#### `public string Kind { get; set; }`

Gets or sets pack kind ("base", "campaign", or "mod").

#### `public string? MinEngineVersion { get; set; }`

Gets or sets optional minimum engine SemVer.

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public int? RecommendedLevelMax { get; set; }`

Gets or sets recommended maximum level.

#### `public int? RecommendedLevelMin { get; set; }`

Gets or sets recommended minimum level.

#### `public string? StartingSceneId { get; set; }`

Gets or sets campaign starting scene id.

#### `public string[] Tags { get; set; }`

Gets or sets tags.

#### `public string[] TargetCampaignIds { get; set; }`

Gets or sets target campaign ids when Kind == "mod" (empty means universal unless restricted by dependencies).

#### `public string Version { get; set; }`

Gets or sets SemVer string.

#### `public string? WorldMode { get; set; }`

Gets or sets campaign world mode ("authored", "procedural", "hybrid") when Kind == "campaign".

#### `public WorldgenPresetMessage[] WorldgenPresets { get; set; }`

Gets or sets worldgen presets declared by this generator/campaign pack.

#### `public string[] WorldgenThemeIds { get; set; }`

Gets or sets worldgen theme ids supported by this campaign.

## `CopyVaultCharacterRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request creating an explicit independent copy of a vault character.

### Constructors

#### `public CopyVaultCharacterRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets source vault character id.

## `CreateLobbyRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request creating a lobby.

### Constructors

#### `public CreateLobbyRequest()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets host display name.

#### `public Guid PlayerId { get; set; }`

Gets or sets host player id.

#### `public LobbySettingsMessage Settings { get; set; }`

Gets or sets lobby settings.

## `CreateProfileRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request creating a server-local player profile.

### Constructors

#### `public CreateProfileRequest()`

### Properties

#### `public string? Avatar { get; set; }`

Gets or sets optional avatar id/url.

#### `public string? Color { get; set; }`

Gets or sets optional color string.

#### `public string Password { get; set; }`

Gets or sets password.

#### `public string Username { get; set; }`

Gets or sets login username.

## `CreateProfileResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response with newly created profile.

### Constructors

#### `public CreateProfileResponse()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public string FriendTag { get; set; }`

Gets or sets friend tag.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public string Username { get; set; }`

Gets or sets username.

## `CreationCancelRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Client request to cancel an in-progress creation draft.

### Constructors

#### `public CreationCancelRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets the creating player id.

## `CreationCancelledMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server confirmation that a creation draft was cancelled.

### Constructors

#### `public CreationCancelledMessage()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `CreationChoiceRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Client request carrying a creation step choice or navigation command.

### Constructors

#### `public CreationChoiceRequest()`

### Properties

#### `public int? AbilityScoreMethod { get; set; }`

Gets or sets the AbilityScoreMethod integer value.

#### `public Dictionary<string, int>? AbilityScores { get; set; }`

Gets or sets base ability scores keyed by ability name.

#### `public string? BackgroundEquipmentOptionId { get; set; }`

Gets or sets the background equipment option id.

#### `public Dictionary<string, int>? BackgroundIncreases { get; set; }`

Gets or sets background increases keyed by ability name.

#### `public string[]? Cantrips { get; set; }`

Gets or sets chosen cantrips.

#### `public string? CharacterName { get; set; }`

Gets or sets the character name for SetName choices.

#### `public string? ClassEquipmentOptionId { get; set; }`

Gets or sets the class equipment option id.

#### `public string? Id { get; set; }`

Gets or sets the primary option id.

#### `public string[]? Ids { get; set; }`

Gets or sets multiple selected ids.

#### `public string[]? Invocations { get; set; }`

Gets or sets chosen invocations.

#### `public int Kind { get; set; }`

Gets or sets the CreationChoiceKind integer value.

#### `public Guid PlayerId { get; set; }`

Gets or sets the creating player id.

#### `public string[]? PreparedSpells { get; set; }`

Gets or sets chosen prepared spells.

#### `public string? SecondaryId { get; set; }`

Gets or sets the secondary option/lineage/equipment id.

#### `public string[]? Spellbook { get; set; }`

Gets or sets chosen spellbook spells.

#### `public int? TargetStep { get; set; }`

Gets or sets the target CreationStep integer value for navigation.

## `CreationErrorResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Structured creation error response.

### Constructors

#### `public CreationErrorResponse()`

### Properties

#### `public string Code { get; set; }`

Gets or sets stable error code.

#### `public string Message { get; set; }`

Gets or sets human-readable error message.

## `CreationFinalizeRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request explicit finalization from the creation Review step.

### Constructors

#### `public CreationFinalizeRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets creating player id.

## `CreationNameSuggestionsRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request content-aware character name suggestions for the current draft.

### Constructors

#### `public CreationNameSuggestionsRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets creating player id.

## `CreationNameSuggestionsResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response carrying suggested character names.

### Constructors

#### `public CreationNameSuggestionsResponse()`

### Properties

#### `public string? Code { get; set; }`

Gets or sets error code.

#### `public string? Message { get; set; }`

Gets or sets error message.

#### `public string[] Names { get; set; }`

Gets or sets suggested names.

#### `public bool Success { get; set; }`

Gets or sets whether suggestion succeeded.

## `CreationOptionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One selectable creation option.

### Constructors

#### `public CreationOptionMessage()`

### Properties

#### `public string? Description { get; set; }`

Gets or sets optional description.

#### `public string Id { get; set; }`

Gets or sets option id.

#### `public string Label { get; set; }`

Gets or sets display label.

#### `public Dictionary<string, string>? Metadata { get; set; }`

Gets or sets optional metadata.

## `CreationPreviewMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server-derived, non-mutating preview of a character creation draft.

### Constructors

#### `public CreationPreviewMessage()`

### Properties

#### `public Dictionary<string, int> AbilityModifiers { get; set; }`

Gets or sets ability modifiers keyed by ability name.

#### `public Dictionary<string, int> AbilityScores { get; set; }`

Gets or sets final ability scores keyed by ability name.

#### `public string? Alignment { get; set; }`

Gets or sets chosen alignment display name.

#### `public int? ArmorClass { get; set; }`

Gets or sets preview armor class once equipment is chosen.

#### `public string? BackgroundId { get; set; }`

Gets or sets chosen background id.

#### `public string[] Cantrips { get; set; }`

Gets or sets preview cantrip ids.

#### `public string? ClassId { get; set; }`

Gets or sets chosen class id.

#### `public long? CurrencyCopper { get; set; }`

Gets or sets preview currency in copper pieces.

#### `public string[] EquipmentItemIds { get; set; }`

Gets or sets preview equipment item ids.

#### `public string[] FeatIds { get; set; }`

Gets or sets preview feat ids.

#### `public string[] FeatureIds { get; set; }`

Gets or sets preview feature ids.

#### `public bool HasAbilityScores { get; set; }`

Gets or sets whether base ability scores have been assigned.

#### `public int? HitDie { get; set; }`

Gets or sets class Hit Die size.

#### `public int? Initiative { get; set; }`

Gets or sets preview initiative modifier.

#### `public bool IsComplete { get; set; }`

Gets or sets whether the draft is complete and awaiting final review confirmation.

#### `public string[] Languages { get; set; }`

Gets or sets preview languages.

#### `public string? LineageId { get; set; }`

Gets or sets chosen lineage id.

#### `public int? MaxHp { get; set; }`

Gets or sets preview maximum HP.

#### `public string? Name { get; set; }`

Gets or sets chosen character name.

#### `public int? PassivePerception { get; set; }`

Gets or sets preview passive Perception.

#### `public string[] PreparedSpells { get; set; }`

Gets or sets preview prepared spell ids.

#### `public int? ProficiencyBonus { get; set; }`

Gets or sets preview proficiency bonus.

#### `public CreationSkillPreviewMessage[] Skills { get; set; }`

Gets or sets preview skills.

#### `public string? SpeciesId { get; set; }`

Gets or sets chosen species id.

#### `public int? SpellAttackBonus { get; set; }`

Gets or sets preview spell attack bonus.

#### `public int? SpellSaveDC { get; set; }`

Gets or sets preview spell save DC.

#### `public string[] Spellbook { get; set; }`

Gets or sets preview spellbook spell ids.

#### `public string[] TraitIds { get; set; }`

Gets or sets preview trait ids.

#### `public CreationWeaponAttackMessage[] WeaponAttacks { get; set; }`

Gets or sets preview weapon attacks.

#### `public string[] WeaponMasteries { get; set; }`

Gets or sets preview weapon mastery ids.

## `CreationRollScoresRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request a server-side 4d6-drop-lowest rolled ability score preview.

### Constructors

#### `public CreationRollScoresRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets creating player id.

## `CreationRollScoresResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response carrying server-rolled base ability scores for preview/acceptance.

### Constructors

#### `public CreationRollScoresResponse()`

### Properties

#### `public string? Code { get; set; }`

Gets or sets error code.

#### `public string? Message { get; set; }`

Gets or sets error message.

#### `public Dictionary<string, int> Scores { get; set; }`

Gets or sets rolled base scores keyed by ability name.

#### `public bool Success { get; set; }`

Gets or sets whether rolling succeeded.

## `CreationSelectionConfirmed`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server confirmation that a creation selection was accepted.

### Constructors

#### `public CreationSelectionConfirmed()`

### Properties

#### `public bool Advanced { get; set; }`

Gets or sets whether the step advanced.

#### `public bool IsComplete { get; set; }`

Gets or sets whether the draft is ready to complete.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public int Step { get; set; }`

Gets or sets current CreationStep integer value.

#### `public string StepName { get; set; }`

Gets or sets current step name.

#### `public int StepNumber { get; set; }`

Gets or sets current step number.

## `CreationSkillPreviewMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Preview of one skill on the creation preview.

### Constructors

#### `public CreationSkillPreviewMessage()`

### Properties

#### `public string Ability { get; set; }`

Gets or sets default ability name.

#### `public int Bonus { get; set; }`

Gets or sets total skill bonus.

#### `public bool Expertise { get; set; }`

Gets or sets whether the character has expertise.

#### `public string Name { get; set; }`

Gets or sets skill display name.

#### `public bool Proficient { get; set; }`

Gets or sets whether the character is proficient.

#### `public string SkillId { get; set; }`

Gets or sets skill id.

## `CreationStartRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Client request to begin character creation.

### Constructors

#### `public CreationStartRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets the creating player id.

## `CreationStepResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response containing current step progress and options.

### Constructors

#### `public CreationStepResponse()`

### Properties

#### `public int[] CompletedSteps { get; set; }`

Gets or sets completed step integer values.

#### `public bool IsComplete { get; set; }`

Gets or sets whether the draft is ready to complete.

#### `public int MaxSelections { get; set; }`

Gets or sets the maximum number of selections for the step.

#### `public Dictionary<string, string>? Metadata { get; set; }`

Gets or sets optional extra step metadata.

#### `public int MinSelections { get; set; }`

Gets or sets the minimum number of selections for the step.

#### `public CreationOptionMessage[] Options { get; set; }`

Gets or sets current step options.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public CreationPreviewMessage? Preview { get; set; }`

Gets or sets server-calculated live preview for the current draft.

#### `public string? Prompt { get; set; }`

Gets or sets the client-facing instruction for the current step.

#### `public int Step { get; set; }`

Gets or sets CreationStep integer value.

#### `public string StepName { get; set; }`

Gets or sets step name.

#### `public int StepNumber { get; set; }`

Gets or sets one-based step number.

## `CreationWeaponAttackMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Preview of one weapon attack line on the creation preview.

### Constructors

#### `public CreationWeaponAttackMessage()`

### Properties

#### `public int AttackBonus { get; set; }`

Gets or sets attack bonus.

#### `public string DamageSummary { get; set; }`

Gets or sets damage summary.

#### `public string ItemId { get; set; }`

Gets or sets weapon item id.

#### `public string? MasteryProperty { get; set; }`

Gets or sets optional weapon mastery property.

#### `public bool Proficient { get; set; }`

Gets or sets whether the character is proficient with the weapon.

#### `public string WeaponName { get; set; }`

Gets or sets weapon display name.

## `DeleteOrphanedSavesRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Owner request to delete legacy/orphaned save files.

### Constructors

#### `public DeleteOrphanedSavesRequest()`

### Properties

#### `public bool Confirm { get; set; }`

Gets or sets explicit confirmation flag.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `DeleteSaveRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Host request deleting a save slot.

### Constructors

#### `public DeleteSaveRequest()`

### Properties

#### `public bool ConfirmModChanges { get; set; }`

Gets or sets explicit host confirmation when modifying active mods on load.

#### `public string[]? OverrideModPackIds { get; set; }`

Gets or sets optional override mod pack ids (when adding or removing unreferenced mods).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public bool ResumeAsLobby { get; set; }`

Gets or sets whether to open a Co-op Resume Lobby instead of launching immediately.

#### `public string SaveId { get; set; }`

Gets or sets save slot id.

## `DeleteVaultCharacterRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request deleting a vault character.

### Constructors

#### `public DeleteVaultCharacterRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public bool Unlink { get; set; }`

Gets or sets whether linked campaign copies should be detached before deletion.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets vault character id.

## `DialogueChoiceMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One choice displayed in a dialogue node.

### Constructors

#### `public DialogueChoiceMessage()`

### Properties

#### `public bool Available { get; set; }`

Gets or sets whether this choice is currently selectable.

#### `public string ChoiceId { get; set; }`

Gets or sets choice id.

#### `public string? DisabledReason { get; set; }`

Gets or sets optional reason when unavailable.

#### `public bool EndsDialogue { get; set; }`

Gets or sets whether this choice ends the conversation.

#### `public string Text { get; set; }`

Gets or sets rendered choice text.

## `DialogueStateResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response representing the current dialogue node state.

### Constructors

#### `public DialogueStateResponse()`

### Properties

#### `public DialogueChoiceMessage[] Choices { get; set; }`

Gets or sets choices to display.

#### `public string DialogueId { get; set; }`

Gets or sets dialogue id.

#### `public bool Ended { get; set; }`

Gets or sets whether the conversation has ended.

#### `public string[] Feedback { get; set; }`

Gets or sets feedback messages (skill check rolls, quest updates, rewards).

#### `public string NodeId { get; set; }`

Gets or sets node id.

#### `public GameSnapshotResponse? Snapshot { get; set; }`

Gets or sets updated game snapshot.

#### `public string Speaker { get; set; }`

Gets or sets speaker display name.

#### `public string Text { get; set; }`

Gets or sets interpolated node text.

## `DismissActiveServiceRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to dismiss an active purchased service such as a hired specialist.

### Constructors

#### `public DismissActiveServiceRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string ServiceId { get; set; }`

Gets or sets service id to dismiss.

## `DismissQuestRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to dismiss terminal quest entries from the journal list.

### Constructors

#### `public DismissQuestRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string QuestId { get; set; }`

Gets or sets quest id to dismiss, or "*" to dismiss all terminal quests.

## `DropInventoryItemRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request dropping an inventory item onto the current local scene.

### Constructors

#### `public DropInventoryItemRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id.

#### `public string EntryId { get; set; }`

Gets or sets inventory entry id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int Quantity { get; set; }`

Gets or sets quantity to drop.

## `DuplicateSaveRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Owner request to duplicate an owned save slot into a new slot.

### Constructors

#### `public DuplicateSaveRequest()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets optional display name for the copy (blank uses 'Copy of ...').

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string SaveId { get; set; }`

Gets or sets source save slot id.

## `EndAttunementInventoryItemRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request ending attunement to an inventory item through a focused Short Rest.

### Constructors

#### `public EndAttunementInventoryItemRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id.

#### `public string EntryId { get; set; }`

Gets or sets inventory entry id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `EquipInventoryItemRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request equipping an inventory item.

### Constructors

#### `public EquipInventoryItemRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id.

#### `public string EntryId { get; set; }`

Gets or sets entry id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int? Slot { get; set; }`

Gets or sets optional equipment slot int value.

## `ExplorationDisarmTrapRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request attempting to disarm a detected trap.

### Constructors

#### `public ExplorationDisarmTrapRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string TrapId { get; set; }`

Gets or sets trap id.

## `ExplorationDoorActionRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request interacting with a scene door.

### Constructors

#### `public ExplorationDoorActionRequest()`

### Properties

#### `public string Action { get; set; }`

Gets or sets action: pick, bash, open, or close.

#### `public string DoorId { get; set; }`

Gets or sets door id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ExplorationHideRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request attempting the Hide action in exploration.

### Constructors

#### `public ExplorationHideRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ExplorationMoveRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request moving the controlled character one grid step during exploration.

### Constructors

#### `public ExplorationMoveRequest()`

### Properties

#### `public int Dx { get; set; }`

Gets or sets grid x delta (-1, 0, or 1).

#### `public int Dy { get; set; }`

Gets or sets grid y delta (-1, 0, or 1).

#### `public int Dz { get; set; }`

Gets or sets optional vertical layer delta (-1, 0, or 1) for traversing a vertical connector.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ExplorationPickpocketRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request attempting to pickpocket a nearby target.

### Constructors

#### `public ExplorationPickpocketRequest()`

### Properties

#### `public int CurrencyCopper { get; set; }`

Gets or sets copper amount to steal.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string? ItemId { get; set; }`

Gets or sets optional item id to steal.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int Quantity { get; set; }`

Gets or sets item quantity to steal.

#### `public string TargetId { get; set; }`

Gets or sets target NPC or merchant id.

## `ExplorationRecoverStableRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request waiting 1d4 hours out of combat for a Stable 0 HP character to regain 1 HP.

### Constructors

#### `public ExplorationRecoverStableRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ExplorationRestRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request taking a Short Rest (1 hour, optional party Hit Dice/spell preparation) or Long Rest (8 hours) out of combat.

### Constructors

#### `public ExplorationRestRequest()`

### Properties

#### `public RestCharacterChoiceMessage[]? CharacterChoices { get; set; }`

Gets or sets per-character choices for characters controlled by the requesting player.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int RestKind { get; set; }`

Gets or sets RestKind integer value (0 = ShortRest, 1 = LongRest).

## `ExplorationSearchRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request searching the current scene for hidden features.

### Constructors

#### `public ExplorationSearchRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ExplorationTravelRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to travel from the current scene through a scene exit trigger.

### Constructors

#### `public ExplorationTravelRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string TargetSceneId { get; set; }`

Gets or sets destination scene id.

## `ExportProceduralWorldIssue`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Structured export or validation issue.

### Constructors

#### `public ExportProceduralWorldIssue()`

### Properties

#### `public string Code { get; set; }`

Gets or sets machine-readable issue code.

#### `public string Message { get; set; }`

Gets or sets human-readable issue message.

## `ExportProceduralWorldRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Host request to export a generated procedural world as a deterministic .3drpgpack archive.

### Constructors

#### `public ExportProceduralWorldRequest()`

### Properties

#### `public string? FileName { get; set; }`

Gets or sets optional plain output filename inside the server exports directory.

#### `public Guid GameId { get; set; }`

Gets or sets optional active game session id to export (when both GameId and SaveId are empty, resolves the player's active session).

#### `public bool InstallInPackRegistry { get; set; }`

Gets or sets whether to also install the exported archive into the Content Pack Registry.

#### `public bool Overwrite { get; set; }`

Gets or sets whether to overwrite an existing exported archive file.

#### `public string? PackId { get; set; }`

Gets or sets optional explicit exported pack id override.

#### `public string? PackVersion { get; set; }`

Gets or sets optional exported pack SemVer override (defaults to 1.0.0).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string? SaveId { get; set; }`

Gets or sets optional saved procedural world slot id to export without resuming it.

## `ExportProceduralWorldResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response describing a procedural world export result, archive artifact metadata, and counts.

### Constructors

#### `public ExportProceduralWorldResponse()`

### Properties

#### `public byte[] ArchiveBytes { get; set; }`

Gets or sets deterministic archive bytes so clients may save a local copy.

#### `public string ArchiveFileName { get; set; }`

Gets or sets archive filename.

#### `public string ArchiveHash { get; set; }`

Gets or sets lowercase SHA-256 archive hash.

#### `public string ArchivePath { get; set; }`

Gets or sets absolute path to the archive written on the server.

#### `public long ArchiveSizeBytes { get; set; }`

Gets or sets archive size in bytes.

#### `public string? Code { get; set; }`

Gets or sets structured failure code when unsuccessful.

#### `public int DialogueCount { get; set; }`

Gets or sets number of exported generated dialogue graphs.

#### `public int EconomyPolicyCount { get; set; }`

Gets or sets number of exported generated economy policies.

#### `public int EncounterTableCount { get; set; }`

Gets or sets number of referenced encounter tables copied into the archive.

#### `public ExportProceduralWorldIssue[] Errors { get; set; }`

Gets or sets structured blocking export errors.

#### `public int FactionCount { get; set; }`

Gets or sets number of exported generated factions.

#### `public Guid GameId { get; set; }`

Gets or sets source active game id when available.

#### `public string? InstallCode { get; set; }`

Gets or sets structured installation failure code when installation was attempted and failed.

#### `public string InstallMessage { get; set; }`

Gets or sets installation status or failure message.

#### `public bool Installed { get; set; }`

Gets or sets whether the exported archive was installed into the Pack Registry.

#### `public ContentPackSummaryMessage? InstalledPack { get; set; }`

Gets or sets installed pack summary when installation succeeded.

#### `public int JurisdictionCount { get; set; }`

Gets or sets number of exported generated jurisdictions.

#### `public string ManifestDescription { get; set; }`

Gets or sets exported manifest description.

#### `public string ManifestName { get; set; }`

Gets or sets exported manifest display name.

#### `public int MerchantCount { get; set; }`

Gets or sets number of exported generated merchants.

#### `public string Message { get; set; }`

Gets or sets human-readable status or failure message.

#### `public string PackId { get; set; }`

Gets or sets resolved exported pack id.

#### `public string PackVersion { get; set; }`

Gets or sets resolved exported pack SemVer.

#### `public string? SaveId { get; set; }`

Gets or sets source save slot id when exported from a save.

#### `public int SceneCount { get; set; }`

Gets or sets number of exported scenes.

#### `public string SourceKind { get; set; }`

Gets or sets export source kind ("active" or "save").

#### `public bool Success { get; set; }`

Gets or sets whether the archive export succeeded.

#### `public string[] Warnings { get; set; }`

Gets or sets non-fatal export and installation warnings.

#### `public string WorldName { get; set; }`

Gets or sets player-facing world name used in the export.

#### `public int WorldNpcCount { get; set; }`

Gets or sets number of exported world NPCs.

## `ExtractFromContainerRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request moving an item out of a container to the top-level inventory.

### Constructors

#### `public ExtractFromContainerRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id.

#### `public string ContainedEntryId { get; set; }`

Gets or sets contained entry id.

#### `public string ContainerEntryId { get; set; }`

Gets or sets container entry id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int Quantity { get; set; }`

Gets or sets quantity to extract.

## `FactionStandingMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One faction standing summary.

### Constructors

#### `public FactionStandingMessage()`

### Properties

#### `public string FactionId { get; set; }`

Gets or sets faction id.

#### `public string GuardResponse { get; set; }`

Gets or sets guard response at current tier.

#### `public string Name { get; set; }`

Gets or sets faction name.

#### `public int Reputation { get; set; }`

Gets or sets numeric reputation.

#### `public string TierName { get; set; }`

Gets or sets resolved tier name.

## `FactionsAndBountyResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response reporting faction standings and local jurisdiction law status.

### Constructors

#### `public FactionsAndBountyResponse()`

### Properties

#### `public FactionStandingMessage[] Factions { get; set; }`

Gets or sets faction standings.

#### `public JurisdictionStatusMessage[] Jurisdictions { get; set; }`

Gets or sets jurisdiction statuses.

## `FrameTooLargeException`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`
- **Base type:** `IOException`
- **Implements:** `ISerializable`

Thrown when a frame declares a payload length greater than the allowed maximum.

### Constructors

#### `public FrameTooLargeException(int declaredLength, int maxFrameBytes)`

Initializes a new instance of the `FrameTooLargeException` class.

**Parameters:**

- `declaredLength` (`int`): Declared payload length.
- `maxFrameBytes` (`int`): Allowed maximum payload length.

### Properties

#### `public int DeclaredLength { get; }`

Gets the declared payload length.

#### `public int MaxFrameBytes { get; }`

Gets the allowed maximum payload length.

## `FriendListUpdatedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Friend list update / response.

### Constructors

#### `public FriendListUpdatedEvent()`

### Properties

#### `public FriendProfileMessage[] Friends { get; set; }`

Gets or sets friends.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `FriendProfileMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Friend profile DTO.

### Constructors

#### `public FriendProfileMessage()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public string FriendTag { get; set; }`

Gets or sets friend tag.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public int Presence { get; set; }`

Gets or sets presence int value.

## `FriendRequestReceivedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Incoming friend request event.

### Constructors

#### `public FriendRequestReceivedEvent()`

### Properties

#### `public long CreatedAtTicks { get; set; }`

Gets or sets creation UTC ticks.

#### `public Guid FromPlayerId { get; set; }`

Gets or sets requester id.

#### `public Guid ToPlayerId { get; set; }`

Gets or sets recipient id.

## `GameActionResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Result of an exploration/game action plus refreshed snapshot.

### Constructors

#### `public GameActionResponse()`

### Properties

#### `public string Message { get; set; }`

Gets or sets human-readable result message.

#### `public GameSnapshotResponse Snapshot { get; set; }`

Gets or sets refreshed snapshot.

#### `public bool Success { get; set; }`

Gets or sets whether the action succeeded.

## `GameActiveEffectMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Presentation-ready active condition or effect entry for snapshots and character detail.

### Constructors

#### `public GameActiveEffectMessage()`

### Properties

#### `public string? ConditionId { get; set; }`

Gets or sets optional condition content id.

#### `public string Description { get; set; }`

Gets or sets condition/effect description.

#### `public int DurationBoundary { get; set; }`

Gets or sets duration boundary int value (Domain.DurationBoundary).

#### `public string DurationText { get; set; }`

Gets or sets formatted duration text.

#### `public int DurationType { get; set; }`

Gets or sets duration type int value (Domain.DurationType).

#### `public int DurationValue { get; set; }`

Gets or sets duration value.

#### `public string Id { get; set; }`

Gets or sets effect identifier.

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public bool RequiresConcentration { get; set; }`

Gets or sets whether the effect requires concentration.

#### `public string? SourceName { get; set; }`

Gets or sets public source display name when available.

## `GameActiveServiceMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One active purchased service status entry embedded in a game snapshot.

### Constructors

#### `public GameActiveServiceMessage()`

### Properties

#### `public string Description { get; set; }`

Gets or sets service description.

#### `public long ExpiresAtSeconds { get; set; }`

Gets or sets game-clock second when the service expires.

#### `public string Name { get; set; }`

Gets or sets service display name.

#### `public long RemainingSeconds { get; set; }`

Gets or sets remaining duration in seconds.

#### `public string ServiceId { get; set; }`

Gets or sets service id.

## `GameCharacterDetailResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Detailed character sheet, equipment, currency, and inventory.

### Constructors

#### `public GameCharacterDetailResponse()`

### Properties

#### `public Dictionary<string, int> AbilityScores { get; set; }`

Gets or sets ability scores by name.

#### `public GameActiveEffectMessage[] ActiveEffects { get; set; }`

Gets or sets active condition/effect entries.

#### `public string? Alignment { get; set; }`

Gets or sets character alignment display name.

#### `public int ArmorClass { get; set; }`

Gets or sets armor class.

#### `public string[] ArmorTraining { get; set; }`

Gets or sets armor training entries.

#### `public int AttunedCount { get; set; }`

Gets or sets number of currently attuned items.

#### `public string BackgroundId { get; set; }`

Gets or sets background id.

#### `public string BackgroundName { get; set; }`

Gets or sets background name.

#### `public bool CanPrepareSpells { get; set; }`

Gets or sets whether the character currently has an open post-Long-Rest prepared-spell window.

#### `public string[] Cantrips { get; set; }`

Gets or sets known cantrips.

#### `public double CarryCapacity { get; set; }`

Gets or sets carrying capacity in pounds.

#### `public GameSpellOptionMessage[] CastableSpells { get; set; }`

Gets or sets castable spells (cantrips and prepared spells) with metadata.

#### `public Guid CharacterId { get; set; }`

Gets or sets character id.

#### `public GameClassFeatureMessage[] ClassFeatures { get; set; }`

Gets or sets activatable class/subclass feature actions with usage metadata.

#### `public string ClassId { get; set; }`

Gets or sets class id.

#### `public string ClassName { get; set; }`

Gets or sets class name.

#### `public string? ConcentrationDurationText { get; set; }`

Gets or sets formatted concentration duration text when concentrating.

#### `public string? ConcentrationSpellId { get; set; }`

Gets or sets concentration spell content id when concentrating.

#### `public string? ConcentrationSpellName { get; set; }`

Gets or sets concentration spell display name when concentrating.

#### `public Dictionary<string, int> Currency { get; set; }`

Gets or sets currency totals by denomination.

#### `public int CurrentHp { get; set; }`

Gets or sets current hit points.

#### `public int DeathSaveFailures { get; set; }`

Gets or sets death save failures.

#### `public int DeathSaveSuccesses { get; set; }`

Gets or sets death save successes.

#### `public GameEquippedItemMessage[] Equipped { get; set; }`

Gets or sets equipped items.

#### `public int Exhaustion { get; set; }`

Gets or sets exhaustion level (0-6).

#### `public int ExperiencePoints { get; set; }`

Gets or sets current experience points.

#### `public string[] ExpertiseSkills { get; set; }`

Gets or sets skill ids with Expertise.

#### `public Dictionary<string, string> ExtraSheetRows { get; set; }`

Gets or sets generic data-driven key/value rows for content/mod attributes.

#### `public string[] Feats { get; set; }`

Gets or sets feat names (Origin feat, Fighting Style, ASI feats).

#### `public GameFeatureSummaryMessage[] Features { get; set; }`

Gets or sets unlocked features.

#### `public int HitDie { get; set; }`

Gets or sets hit die size.

#### `public bool InCombat { get; set; }`

Gets or sets whether the session is currently in active combat.

#### `public int Initiative { get; set; }`

Gets or sets initiative modifier.

#### `public GameInventoryEntryMessage[] Inventory { get; set; }`

Gets or sets inventory entries.

#### `public bool IsDead { get; set; }`

Gets or sets whether the character is dead.

#### `public bool IsStable { get; set; }`

Gets or sets whether this character is Stable at 0 HP.

#### `public GameSpellOptionMessage[] KnownSpells { get; set; }`

Gets or sets all known/spellbook spells with readied/prepared status and full descriptions.

#### `public string[] Languages { get; set; }`

Gets or sets known language names.

#### `public int Level { get; set; }`

Gets or sets level.

#### `public string? LineageId { get; set; }`

Gets or sets optional lineage id.

#### `public GameRestSwapGroupMessage[] LongRestSwapGroups { get; set; }`

Gets or sets rest-swap groups available on a Long Rest.

#### `public int MaxAttuned { get; set; }`

Gets or sets maximum attuned items.

#### `public int MaxHp { get; set; }`

Gets or sets maximum hit points.

#### `public Dictionary<int, int> MaxSpellSlots { get; set; }`

Gets or sets maximum spell slots by spell level.

#### `public string Name { get; set; }`

Gets or sets name.

#### `public int NextLevelXp { get; set; }`

Gets or sets XP required for the next level.

#### `public GameOptionActionMessage[] OptionActions { get; set; }`

Gets or sets structured active/triggered option actions with usage metadata.

#### `public int PassivePerception { get; set; }`

Gets or sets Passive Perception score.

#### `public int PendingLevelUps { get; set; }`

Gets or sets number of pending level-ups available.

#### `public GameSpellOptionMessage[] PrepareSpellCandidates { get; set; }`

Gets or sets legal prepared-spell candidates with current prepared status.

#### `public int PreparedSpellLimit { get; set; }`

Gets or sets maximum prepared spells for the character's spellcasting class.

#### `public string[] PreparedSpells { get; set; }`

Gets or sets prepared spells.

#### `public int ProficiencyBonus { get; set; }`

Gets or sets proficiency bonus.

#### `public string[] SavingThrows { get; set; }`

Gets or sets proficient saving throws.

#### `public GameRestSwapGroupMessage[] ShortRestSwapGroups { get; set; }`

Gets or sets rest-swap groups available on a Short Rest.

#### `public string[] Skills { get; set; }`

Gets or sets proficient skills.

#### `public string SpeciesId { get; set; }`

Gets or sets species id.

#### `public string SpeciesName { get; set; }`

Gets or sets species name.

#### `public int Speed { get; set; }`

Gets or sets speed in feet.

#### `public int? SpellAttackBonus { get; set; }`

Gets or sets spell attack bonus when character is a caster.

#### `public int? SpellSaveDC { get; set; }`

Gets or sets spell save DC when character is a caster.

#### `public Dictionary<int, int> SpellSlots { get; set; }`

Gets or sets remaining spell slots keyed by spell level.

#### `public string[] Spellbook { get; set; }`

Gets or sets spellbook spells.

#### `public int TemporaryHp { get; set; }`

Gets or sets temporary hit points.

#### `public string[] ToolProficiencies { get; set; }`

Gets or sets tool proficiency names.

#### `public double TotalWeight { get; set; }`

Gets or sets total carried weight.

#### `public string[] Traits { get; set; }`

Gets or sets species and lineage trait names.

#### `public string[] WeaponAttacks { get; set; }`

Gets or sets formatted weapon attack and damage lines.

#### `public string[] WeaponMasteries { get; set; }`

Gets or sets mastered weapon labels (with mastery property).

#### `public GameWeaponMasteryOptionMessage[] WeaponMasteryLearnOptions { get; set; }`

Gets or sets valid proficient weapons with a Mastery property available to learn.

#### `public GameWeaponMasteryOptionMessage[] WeaponMasteryReplaceOptions { get; set; }`

Gets or sets valid currently mastered weapon options for a Long Rest Weapon Mastery swap.

#### `public string[] WeaponProficiencies { get; set; }`

Gets or sets weapon proficiency entries.

## `GameCharacterManagementResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Result of a post-creation management action plus refreshed detail and snapshot.

### Constructors

#### `public GameCharacterManagementResponse()`

### Properties

#### `public GameCharacterDetailResponse Detail { get; set; }`

Gets or sets refreshed character detail.

#### `public string Message { get; set; }`

Gets or sets result message.

#### `public GameSnapshotResponse Snapshot { get; set; }`

Gets or sets refreshed snapshot.

#### `public bool Success { get; set; }`

Gets or sets whether the action succeeded.

## `GameChatChannel`

- **Assembly:** `Engine.Protocol`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

In-game chat channel.

### Values

#### `Party = 0`

Player-role party chat.

#### `Whisper = 1`

Direct member-to-member whisper.

#### `System = 2`

Server-authored system notice.

## `GameChatHistoryResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response carrying chat history visible to the requesting participant.

### Constructors

#### `public GameChatHistoryResponse()`

### Properties

#### `public GameChatMessageEvent[] Messages { get; set; }`

Gets or sets visible messages in chronological order.

## `GameChatMessageEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Stamped in-game chat message event.

### Constructors

#### `public GameChatMessageEvent()`

### Properties

#### `public GameChatChannel Channel { get; set; }`

Gets or sets channel.

#### `public long GameElapsedSeconds { get; set; }`

Gets or sets game elapsed seconds.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public bool IsSystem { get; set; }`

Gets or sets whether this is a server-authored system notice.

#### `public string? LanguageId { get; set; }`

Gets or sets optional language id used for this message.

#### `public string? LanguageName { get; set; }`

Gets or sets optional display name of the language used for this message.

#### `public Guid MessageId { get; set; }`

Gets or sets unique message id.

#### `public Guid? RecipientId { get; set; }`

Gets or sets whisper recipient player id when applicable.

#### `public string? RecipientName { get; set; }`

Gets or sets whisper recipient display name when applicable.

#### `public Guid SenderId { get; set; }`

Gets or sets sender player id (empty for system messages).

#### `public string SenderName { get; set; }`

Gets or sets sender display name.

#### `public int SenderRole { get; set; }`

Gets or sets sender role int value (Player=0, Spectator=1, System=2).

#### `public string Text { get; set; }`

Gets or sets sanitized message text.

#### `public long TimestampUtcTicks { get; set; }`

Gets or sets server UTC timestamp ticks.

## `GameChatRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request sending an in-game chat message.

### Constructors

#### `public GameChatRequest()`

### Properties

#### `public GameChatChannel Channel { get; set; }`

Gets or sets target channel.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string? LanguageId { get; set; }`

Gets or sets optional in-character language id; recipients who do not know it see an unintelligible notice.

#### `public Guid PlayerId { get; set; }`

Gets or sets sender player id.

#### `public string? RecipientName { get; set; }`

Gets or sets whisper recipient display name when Channel is Whisper.

#### `public string Text { get; set; }`

Gets or sets message text.

## `GameClassFeatureMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Player-facing summary of an activatable class or subclass feature.

### Constructors

#### `public GameClassFeatureMessage()`

### Properties

#### `public string Activation { get; set; }`

Gets or sets activation token (action, bonus-action, reaction, free, on-hit).

#### `public bool CombatOnly { get; set; }`

Gets or sets whether activation is only valid in combat.

#### `public string Description { get; set; }`

Gets or sets feature description.

#### `public string Id { get; set; }`

Gets or sets feature id.

#### `public int? MaxUses { get; set; }`

Gets or sets maximum uses when tracked.

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public string[] OptionIds { get; set; }`

Gets or sets selectable option/mode ids.

#### `public string? Recharge { get; set; }`

Gets or sets recharge token when applicable.

#### `public int? RemainingUses { get; set; }`

Gets or sets remaining uses when tracked.

#### `public bool RequiresTarget { get; set; }`

Gets or sets whether activation expects a target.

#### `public string? ResourceKey { get; set; }`

Gets or sets tracked resource key when applicable.

## `GameCombatSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Combat state snapshot for the TUI combat view.

### Constructors

#### `public GameCombatSnapshotMessage()`

### Properties

#### `public string[] AvailableBonusActions { get; set; }`

Gets or sets bonus actions available to the current player actor.

#### `public Guid CombatId { get; set; }`

Gets or sets combat id.

#### `public GameCombatantSnapshotMessage[] Combatants { get; set; }`

Gets or sets combatants ordered by initiative.

#### `public Guid? CurrentActorId { get; set; }`

Gets or sets current actor id.

#### `public GamePendingReactionMessage? PendingReaction { get; set; }`

Gets or sets the active pending reaction window, if any.

#### `public int Phase { get; set; }`

Gets or sets combat phase int value.

#### `public int Round { get; set; }`

Gets or sets round number.

## `GameCombatantSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Combatant snapshot for the TUI combat view.

### Constructors

#### `public GameCombatantSnapshotMessage()`

### Properties

#### `public int Actions { get; set; }`

Gets or sets remaining actions.

#### `public GameActiveEffectMessage[] ActiveEffects { get; set; }`

Gets or sets active condition/effect entries.

#### `public int ArmorClass { get; set; }`

Gets or sets armor class.

#### `public int AttackRangeFeet { get; set; }`

Gets or sets the best available weapon/monster attack range in feet.

#### `public int BonusActions { get; set; }`

Gets or sets remaining bonus actions.

#### `public string? ConcentrationSpellId { get; set; }`

Gets or sets concentration spell content id when concentrating.

#### `public string? ConcentrationSpellName { get; set; }`

Gets or sets concentration spell display name when concentrating.

#### `public int DeathSaveFailures { get; set; }`

Gets or sets death save failures.

#### `public int DeathSaveSuccesses { get; set; }`

Gets or sets death save successes.

#### `public int Exhaustion { get; set; }`

Gets or sets exhaustion level (0-6).

#### `public bool HasHelpAdvantage { get; set; }`

Gets or sets whether the combatant has Help advantage on their next attack.

#### `public int? HiddenCheckTotal { get; set; }`

Gets or sets the Hidden Stealth check total when visible to its owning player.

#### `public int Hp { get; set; }`

Gets or sets current hit points.

#### `public Guid Id { get; set; }`

Gets or sets combatant id.

#### `public int Initiative { get; set; }`

Gets or sets initiative total.

#### `public bool IsCurrentTurn { get; set; }`

Gets or sets whether it is this combatant's turn.

#### `public bool IsDead { get; set; }`

Gets or sets whether the combatant is dead.

#### `public bool IsDisengaged { get; set; }`

Gets or sets whether the combatant is Disengaged.

#### `public bool IsDodging { get; set; }`

Gets or sets whether the combatant is dodging.

#### `public bool IsHidden { get; set; }`

Gets or sets whether this combatant is Hidden.

#### `public bool IsPlayerCharacter { get; set; }`

Gets or sets whether this is a player character.

#### `public bool IsStable { get; set; }`

Gets or sets whether the combatant is Stable at 0 HP.

#### `public int MaxHp { get; set; }`

Gets or sets maximum hit points.

#### `public string? MonsterId { get; set; }`

Gets or sets monster id when applicable.

#### `public int MovementFeet { get; set; }`

Gets or sets remaining movement in feet.

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public int Reactions { get; set; }`

Gets or sets remaining reactions.

#### `public GameReadiedActionMessage? ReadiedAction { get; set; }`

Gets or sets the combatant's readied action summary, if any.

#### `public string Team { get; set; }`

Gets or sets team name.

#### `public int TemporaryHp { get; set; }`

Gets or sets temporary hit points.

#### `public int X { get; set; }`

Gets or sets grid x coordinate.

#### `public int Y { get; set; }`

Gets or sets grid y coordinate.

#### `public int Z { get; set; }`

Gets or sets vertical elevation layer Z.

## `GameDoorSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Door runtime snapshot for game clients.

### Constructors

#### `public GameDoorSnapshotMessage()`

### Properties

#### `public bool Discovered { get; set; }`

Gets or sets whether a secret door has been discovered.

#### `public string DoorId { get; set; }`

Gets or sets door id.

#### `public bool Locked { get; set; }`

Gets or sets whether the door starts locked.

#### `public bool Open { get; set; }`

Gets or sets whether the door is currently open.

#### `public bool Secret { get; set; }`

Gets or sets whether the door is secret.

#### `public int UnlockDC { get; set; }`

Gets or sets unlock DC when defined.

#### `public bool Unlocked { get; set; }`

Gets or sets whether the door is currently unlocked.

#### `public int X { get; set; }`

Gets or sets grid x coordinate.

#### `public int Y { get; set; }`

Gets or sets grid y coordinate.

#### `public int Z { get; set; }`

Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).

## `GameEquippedItemMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Equipped item summary.

### Constructors

#### `public GameEquippedItemMessage()`

### Properties

#### `public GameItemDetailMessage? Detail { get; set; }`

Gets or sets server-derived canonical item detail for comparison.

#### `public string EntryId { get; set; }`

Gets or sets entry id.

#### `public string ItemId { get; set; }`

Gets or sets item content id.

#### `public string Name { get; set; }`

Gets or sets item name.

#### `public int Slot { get; set; }`

Gets or sets equipment slot int value.

## `GameFeatureSummaryMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Feature summary for character sheet.

### Constructors

#### `public GameFeatureSummaryMessage()`

### Properties

#### `public string Description { get; set; }`

Gets or sets feature description.

#### `public string Id { get; set; }`

Gets or sets feature id.

#### `public int? MaxUses { get; set; }`

Gets or sets maximum uses when tracked.

#### `public string Name { get; set; }`

Gets or sets feature name.

#### `public int? RemainingUses { get; set; }`

Gets or sets remaining uses when tracked.

## `GameInventoryActionResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Result of equip/unequip plus refreshed character detail.

### Constructors

#### `public GameInventoryActionResponse()`

### Properties

#### `public GameCharacterDetailResponse Detail { get; set; }`

Gets or sets refreshed character detail.

#### `public string Message { get; set; }`

Gets or sets result message.

#### `public bool Success { get; set; }`

Gets or sets whether the action succeeded.

## `GameInventoryEntryMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Inventory entry summary.

### Constructors

#### `public GameInventoryEntryMessage()`

### Properties

#### `public int[] AllowedSlots { get; set; }`

Gets or sets allowed equipment slot int values.

#### `public bool Attuned { get; set; }`

Gets or sets whether the item is attuned.

#### `public string? AttunementPrerequisite { get; set; }`

Gets or sets the formatted attunement prerequisite when required.

#### `public bool AttunementPrerequisitesMet { get; set; }`

Gets or sets whether the viewing character meets this item's attunement prerequisites.

#### `public int Charges { get; set; }`

Gets or sets remaining charges.

#### `public GameInventoryEntryMessage[] Contents { get; set; }`

Gets or sets nested container contents.

#### `public string Description { get; set; }`

Gets or sets description.

#### `public GameItemDetailMessage? Detail { get; set; }`

Gets or sets server-derived canonical item detail for inspection and comparison.

#### `public string EntryId { get; set; }`

Gets or sets entry id.

#### `public int? EquippedSlot { get; set; }`

Gets or sets equipped slot int value when equipped.

#### `public bool IsContainer { get; set; }`

Gets or sets whether this item is a container.

#### `public bool IsCursed { get; set; }`

Gets or sets whether this item is cursed.

#### `public bool IsUsable { get; set; }`

Gets or sets whether this item can be actively used via Use Item ([U]).

#### `public string ItemId { get; set; }`

Gets or sets item content id.

#### `public string Name { get; set; }`

Gets or sets item name.

#### `public int Quantity { get; set; }`

Gets or sets quantity.

#### `public bool RequiresAttunement { get; set; }`

Gets or sets whether this item requires attunement.

#### `public bool TargetsEnemy { get; set; }`

Gets or sets whether using this item targets an enemy combatant.

#### `public double Weight { get; set; }`

Gets or sets total weight.

## `GameItemDetailMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server-derived canonical item detail for inspection, sorting, and comparison.

### Constructors

#### `public GameItemDetailMessage()`

### Properties

#### `public int[] AllowedSlots { get; set; }`

Gets or sets allowed equipment slot int values.

#### `public string? AmmunitionType { get; set; }`

Gets or sets ammunition type keyword.

#### `public int? ArmorClassBonus { get; set; }`

Gets or sets flat armor class bonus (for shields and similar items).

#### `public string? ArmorType { get; set; }`

Gets or sets armor type name.

#### `public string? AttunementPrerequisite { get; set; }`

Gets or sets formatted attunement prerequisite.

#### `public int? BaseArmorClass { get; set; }`

Gets or sets base armor class.

#### `public string Category { get; set; }`

Gets or sets item category label (weapon category, armor type, etc.).

#### `public int? ChargesPerCast { get; set; }`

Gets or sets charges per spell cast.

#### `public string? ContainerAllowedItemType { get; set; }`

Gets or sets allowed item type for containers.

#### `public int? ContainerCapacityCount { get; set; }`

Gets or sets container count capacity.

#### `public double? ContainerCapacityWeightLb { get; set; }`

Gets or sets container weight capacity in pounds.

#### `public bool ContainerExtradimensional { get; set; }`

Gets or sets whether the container is extradimensional.

#### `public string? ContainerMaxItemSize { get; set; }`

Gets or sets maximum item size name for containers.

#### `public int ContainerUsedCount { get; set; }`

Gets or sets current container contents count.

#### `public double ContainerUsedWeightLb { get; set; }`

Gets or sets current container contents weight in pounds.

#### `public bool ContainerWeightlessContents { get; set; }`

Gets or sets whether container contents are weightless.

#### `public string? Damage { get; set; }`

Gets or sets weapon damage dice expression.

#### `public string? DamageType { get; set; }`

Gets or sets weapon damage type name.

#### `public string Description { get; set; }`

Gets or sets item description text.

#### `public string[] Effects { get; set; }`

Gets or sets active item effect tags.

#### `public bool IsContainer { get; set; }`

Gets or sets whether the item is a container.

#### `public string? MasteryProperty { get; set; }`

Gets or sets weapon mastery property name.

#### `public int? MaxCharges { get; set; }`

Gets or sets maximum charges.

#### `public int? RangeLongFeet { get; set; }`

Gets or sets long weapon range in feet.

#### `public int? RangeNormalFeet { get; set; }`

Gets or sets normal weapon range in feet.

#### `public string Rarity { get; set; }`

Gets or sets rarity name.

#### `public string? Recharge { get; set; }`

Gets or sets charge recharge description.

#### `public bool RequiresAttunement { get; set; }`

Gets or sets whether the item requires attunement.

#### `public string Size { get; set; }`

Gets or sets effective item size name.

#### `public int? SpellCastLevel { get; set; }`

Gets or sets spell cast level.

#### `public string? SpellId { get; set; }`

Gets or sets magic spell id associated with the item.

#### `public bool StealthDisadvantage { get; set; }`

Gets or sets whether the item imposes stealth disadvantage.

#### `public int? StrengthRequirement { get; set; }`

Gets or sets strength requirement.

#### `public string? ToolAbility { get; set; }`

Gets or sets the ability used for tool checks.

#### `public string? ToolCategory { get; set; }`

Gets or sets tool category name.

#### `public string? ToolProficiencyId { get; set; }`

Gets or sets the tool proficiency id granted or required by the tool.

#### `public string? ToolUse { get; set; }`

Gets or sets the SRD tool-use description.

#### `public string Type { get; set; }`

Gets or sets item type name (e.g. Weapon, Armor, Potion).

#### `public bool Unsupported { get; set; }`

Gets or sets whether the item is marked unsupported by content metadata.

#### `public string? UnsupportedReason { get; set; }`

Gets or sets unsupported reason when provided.

#### `public int ValueCopper { get; set; }`

Gets or sets value in copper pieces.

#### `public string? VersatileDamage { get; set; }`

Gets or sets versatile weapon damage dice expression.

#### `public string[] WeaponProperties { get; set; }`

Gets or sets weapon property names.

#### `public int Weight { get; set; }`

Gets or sets unit weight in pounds.

## `GameLootDropMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One unclaimed loot drop in the current scene.

### Constructors

#### `public GameLootDropMessage()`

### Properties

#### `public int CurrencyCopper { get; set; }`

Gets or sets coins in copper pieces.

#### `public string? ItemId { get; set; }`

Gets or sets optional item content id.

#### `public string Label { get; set; }`

Gets or sets display label for the loot drop.

#### `public Guid LootId { get; set; }`

Gets or sets loot drop id.

#### `public int Quantity { get; set; }`

Gets or sets item quantity (0 when coins only).

#### `public int X { get; set; }`

Gets or sets grid x coordinate.

#### `public int Y { get; set; }`

Gets or sets grid y coordinate.

#### `public int Z { get; set; }`

Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).

## `GameOptionActionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Player-facing summary of an active/triggered chosen option.

### Constructors

#### `public GameOptionActionMessage()`

### Properties

#### `public string? Activation { get; set; }`

Gets or sets activation token.

#### `public int? Cost { get; set; }`

Gets or sets resource cost.

#### `public string Description { get; set; }`

Gets or sets description.

#### `public string Id { get; set; }`

Gets or sets option id.

#### `public string Kind { get; set; }`

Gets or sets mechanic kind.

#### `public int? MaxUses { get; set; }`

Gets or sets maximum owned uses when tracked.

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public int? PerTurn { get; set; }`

Gets or sets per-turn limit.

#### `public string? Recharge { get; set; }`

Gets or sets recharge token.

#### `public int? RemainingUses { get; set; }`

Gets or sets remaining owned uses when tracked.

#### `public string? Resource { get; set; }`

Gets or sets resource id.

#### `public string[] SelectedValues { get; set; }`

Gets or sets selected option/sub-choice values.

#### `public string? Trigger { get; set; }`

Gets or sets trigger token.

## `GamePartyMemberSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Active party member snapshot for TUI/game clients.

### Constructors

#### `public GamePartyMemberSnapshotMessage()`

### Properties

#### `public GameActiveEffectMessage[] ActiveEffects { get; set; }`

Gets or sets active condition/effect entries.

#### `public int ArmorClass { get; set; }`

Gets or sets armor class.

#### `public Guid CharacterId { get; set; }`

Gets or sets character id.

#### `public string ClassId { get; set; }`

Gets or sets class id.

#### `public string? ConcentrationSpellId { get; set; }`

Gets or sets concentration spell content id when concentrating.

#### `public string? ConcentrationSpellName { get; set; }`

Gets or sets concentration spell display name when concentrating.

#### `public int CurrentHp { get; set; }`

Gets or sets current hit points.

#### `public int DeathSaveFailures { get; set; }`

Gets or sets death save failures.

#### `public int DeathSaveSuccesses { get; set; }`

Gets or sets death save successes.

#### `public int Exhaustion { get; set; }`

Gets or sets exhaustion level (0-6).

#### `public int ExperiencePoints { get; set; }`

Gets or sets current experience points.

#### `public int? HiddenCheckTotal { get; set; }`

Gets or sets the Hidden Stealth check total when visible to its owning player.

#### `public int HitDiceRemaining { get; set; }`

Gets or sets remaining unspent Hit Dice for this character.

#### `public int HitDiceTotal { get; set; }`

Gets or sets total Hit Dice for this character.

#### `public bool IsDead { get; set; }`

Gets or sets whether this party member is dead.

#### `public bool IsHidden { get; set; }`

Gets or sets whether this party member is Hidden.

#### `public bool IsStable { get; set; }`

Gets or sets whether this member is Stable at 0 HP.

#### `public int Level { get; set; }`

Gets or sets character level.

#### `public int MaxHp { get; set; }`

Gets or sets maximum hit points.

#### `public string Name { get; set; }`

Gets or sets character name.

#### `public int NextLevelXp { get; set; }`

Gets or sets XP required for the next level.

#### `public Guid OwnerId { get; set; }`

Gets or sets owning player id.

#### `public int PendingLevelUps { get; set; }`

Gets or sets number of pending level-ups available.

#### `public int TemporaryHp { get; set; }`

Gets or sets temporary hit points.

#### `public int X { get; set; }`

Gets or sets grid x coordinate.

#### `public int Y { get; set; }`

Gets or sets grid y coordinate.

#### `public int Z { get; set; }`

Gets or sets vertical elevation layer Z.

## `GamePendingReactionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Presentation summary of the active pending reaction window.

### Constructors

#### `public GamePendingReactionMessage()`

### Properties

#### `public int Kind { get; set; }`

Gets or sets pending reaction kind int value.

#### `public Guid PendingReactionId { get; set; }`

Gets or sets pending reaction window id.

#### `public Guid ReactorId { get; set; }`

Gets or sets current reactor combatant id.

#### `public string ReactorName { get; set; }`

Gets or sets current reactor display name.

#### `public string? ReadiedPayloadSummary { get; set; }`

Gets or sets readied payload summary when Kind is ReadiedAction.

#### `public string Summary { get; set; }`

Gets or sets player-facing trigger summary.

#### `public Guid TriggerSubjectId { get; set; }`

Gets or sets trigger subject combatant id.

#### `public string TriggerSubjectName { get; set; }`

Gets or sets trigger subject display name.

## `GamePendingSharedTimeActionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Snapshot projection of a pending shared-time action (rest or focused-rest attunement) vote.

### Constructors

#### `public GamePendingSharedTimeActionMessage()`

### Properties

#### `public Guid ActionId { get; set; }`

Gets or sets pending action id.

#### `public string Description { get; set; }`

Gets or sets human-readable proposal description.

#### `public int EligibleCount { get; set; }`

Gets or sets number of eligible voters.

#### `public long ExpiresAtUtcTicks { get; set; }`

Gets or sets deadline UTC ticks.

#### `public Guid InitiatorCharacterId { get; set; }`

Gets or sets initiating character id.

#### `public string InitiatorName { get; set; }`

Gets or sets initiating player/character display label.

#### `public Guid InitiatorPlayerId { get; set; }`

Gets or sets initiating player id.

#### `public string Kind { get; set; }`

Gets or sets action kind (short_rest, long_rest, attune, end_attunement).

#### `public GamePendingSharedTimeVoterMessage[] Voters { get; set; }`

Gets or sets eligible voters and their current votes.

#### `public int YesVotes { get; set; }`

Gets or sets number of approve votes cast so far.

## `GamePendingSharedTimeVoterMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Per-voter state in a pending shared-time action vote.

### Constructors

#### `public GamePendingSharedTimeVoterMessage()`

### Properties

#### `public string? ChoiceSummary { get; set; }`

Gets or sets a human-readable summary of this voter's planned personal rest choices.

#### `public string DisplayName { get; set; }`

Gets or sets voter display name.

#### `public int HitDiceToSpend { get; set; }`

Gets or sets requested Hit Dice to spend for this voter's character during a Short Rest.

#### `public Guid PlayerId { get; set; }`

Gets or sets voter player id.

#### `public int Status { get; set; }`

Gets or sets vote status (0 = pending, 1 = approve, 2 = reject).

## `GamePresenceStatus`

- **Assembly:** `Engine.Protocol`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Presence status for session and lobby participants.

### Values

#### `Online = 0`

Connected and recently active.

#### `Away = 1`

Connected but idle or manually away.

#### `Disconnected = 2`

Disconnected within the rejoin grace period.

#### `Reconnecting = 3`

Client-local state while attempting to reconnect.

## `GamePresenceUpdatedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Presence update response/event.

### Constructors

#### `public GamePresenceUpdatedEvent()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public Guid GameId { get; set; }`

Gets or sets game id when applicable.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public GamePresenceStatus PresenceStatus { get; set; }`

Gets or sets resulting presence status.

#### `public long UpdatedAtTicks { get; set; }`

Gets or sets update UTC ticks.

## `GameReadiedActionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Presentation summary of a combatant's readied action.

### Constructors

#### `public GameReadiedActionMessage()`

### Properties

#### `public int PayloadKind { get; set; }`

Gets or sets payload action kind int value.

#### `public string PayloadSummary { get; set; }`

Gets or sets player-facing payload summary.

#### `public string? SpellId { get; set; }`

Gets or sets optional spell id for readied spells.

#### `public int TriggerKind { get; set; }`

Gets or sets trigger kind int value.

#### `public string TriggerSummary { get; set; }`

Gets or sets player-facing trigger summary.

## `GameRestStatusMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Snapshot projection of rest progress, Long Rest cooldown, and interruption metadata.

### Constructors

#### `public GameRestStatusMessage()`

### Properties

#### `public int ActiveRestInterruptions { get; set; }`

Gets or sets number of interruptions recorded on an active Long Rest.

#### `public string? ActiveRestKind { get; set; }`

Gets or sets active rest kind ('ShortRest' or 'LongRest') when a rest is in progress.

#### `public bool ActiveRestShortRestBenefitsApplied { get; set; }`

Gets or sets whether an interrupted Long Rest already granted Short Rest benefits.

#### `public long ActiveRestStartedSeconds { get; set; }`

Gets or sets clock time when the active rest began.

#### `public long? LastLongRestCompletedSeconds { get; set; }`

Gets or sets clock time when the last Long Rest completed.

#### `public long LongRestCooldownSeconds { get; set; }`

Gets or sets the SRD wait time between Long Rests in seconds.

#### `public long? NextLongRestAvailableSeconds { get; set; }`

Gets or sets clock time when the next Long Rest becomes available.

## `GameRestSwapGroupMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One rest-swappable choice group with current selection and options.

### Constructors

#### `public GameRestSwapGroupMessage()`

### Properties

#### `public string[] CurrentOptionIds { get; set; }`

Gets or sets current selection ids.

#### `public string Key { get; set; }`

Gets or sets canonical group/sub-choice key.

#### `public int MaxPicks { get; set; }`

Gets or sets maximum picks.

#### `public int MinPicks { get; set; }`

Gets or sets minimum picks.

#### `public GameRestSwapOptionMessage[] Options { get; set; }`

Gets or sets available options.

#### `public string Prompt { get; set; }`

Gets or sets prompt.

#### `public string Title { get; set; }`

Gets or sets title.

## `GameRestSwapOptionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One selectable option in a rest-swap group.

### Constructors

#### `public GameRestSwapOptionMessage()`

### Properties

#### `public string Description { get; set; }`

Gets or sets option description.

#### `public string Id { get; set; }`

Gets or sets option id.

#### `public string Name { get; set; }`

Gets or sets option display name.

## `GameRestoredEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server event emitted when a running session is restored from a save slot.

### Constructors

#### `public GameRestoredEvent()`

### Properties

#### `public int CharacterCount { get; set; }`

Gets or sets character count.

#### `public long ElapsedSeconds { get; set; }`

Gets or sets elapsed game seconds.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public bool Recovered { get; set; }`

Gets or sets recovered-from-backup flag.

#### `public string SaveId { get; set; }`

Gets or sets save id.

#### `public string? SceneId { get; set; }`

Gets or sets current scene id.

#### `public string[] Warnings { get; set; }`

Gets or sets recovery/migration warnings.

## `GameRuleVariantsMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Session-level alternate rule/world variants active for all players.

### Constructors

#### `public GameRuleVariantsMessage()`

### Properties

#### `public bool EncumbranceVariant { get; set; }`

Gets or sets whether the encumbrance variant is enabled.

#### `public bool MilestoneLeveling { get; set; }`

Gets or sets whether milestone leveling is enabled.

#### `public bool MulticlassingEnabled { get; set; }`

Gets or sets whether multiclassing is enabled.

#### `public bool WeightlessCoins { get; set; }`

Gets or sets whether coins are weightless.

## `GameSceneLightMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One visible light source on the active elevation slice.

### Constructors

#### `public GameSceneLightMessage()`

### Properties

#### `public int BrightRadiusFeet { get; set; }`

Gets or sets bright light radius in feet.

#### `public int DimRadiusFeet { get; set; }`

Gets or sets dim light radius in feet beyond the bright radius.

#### `public bool IsLit { get; set; }`

Gets or sets whether the light source is currently lit.

#### `public string LightSourceId { get; set; }`

Gets or sets light source content id.

#### `public string Name { get; set; }`

Gets or sets light source display name.

#### `public int X { get; set; }`

Gets or sets grid x coordinate.

#### `public int Y { get; set; }`

Gets or sets grid y coordinate.

#### `public int Z { get; set; }`

Gets or sets vertical elevation layer Z.

## `GameSessionParticipantMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One session actor with role and presence status.

### Constructors

#### `public GameSessionParticipantMessage()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public bool IsHost { get; set; }`

Gets or sets whether this participant is the lobby host.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public GamePresenceStatus PresenceStatus { get; set; }`

Gets or sets presence status.

#### `public int Role { get; set; }`

Gets or sets participant role int value (Player=0, Spectator=1).

## `GameSnapshotResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Authoritative game snapshot for the TUI game screen.

### Constructors

#### `public GameSnapshotResponse()`

### Properties

#### `public GamePartyMemberSnapshotMessage[] ActiveParty { get; set; }`

Gets or sets active party snapshots.

#### `public GameActiveServiceMessage[] ActiveServices { get; set; }`

Gets or sets active purchased services (hirelings, temporary benefits) currently in effect.

#### `public int ActiveZ { get; set; }`

Gets or sets the active vertical elevation layer Z.

#### `public int CeilingHeightFeet { get; set; }`

Gets or sets clear ceiling height in feet for `ActiveZ`.

#### `public GameCombatSnapshotMessage? Combat { get; set; }`

Gets or sets active combat snapshot when in combat.

#### `public string? CurrentLightLevel { get; set; }`

Gets or sets the light level ("Bright", "Dim", or "Darkness") at the observing character's cell when known.

#### `public SceneDepthHintSnapshotMessage[] DepthHints { get; set; }`

Gets or sets drop-off depth hints for void cells looking down onto a lower floor.

#### `public GameDoorSnapshotMessage[] Doors { get; set; }`

Gets or sets scene doors visible to the party.

#### `public long ElapsedSeconds { get; set; }`

Gets or sets elapsed clock seconds.

#### `public int ElevationFeet { get; set; }`

Gets or sets canonical floor elevation in feet for `ActiveZ`.

#### `public SceneExitSnapshotMessage[] Exits { get; set; }`

Gets or sets visible exits leading to other scenes.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public int Height { get; set; }`

Gets or sets scene height.

#### `public int HighestZ { get; set; }`

Gets or sets the highest elevation layer Z in the active local scene.

#### `public bool InCombat { get; set; }`

Gets or sets whether combat is active.

#### `public bool IsTutorialCampaign { get; set; }`

Gets or sets whether the active campaign is tagged as a tutorial.

#### `public int LayerCount { get; set; }`

Gets or sets total elevation layer count for the active local scene (0 when not in a local scene).

#### `public SceneLayerSnapshotMessage[] Layers { get; set; }`

Gets or sets full 3D elevation layers (populated when `ProjectionMode` is `Full3D`).

#### `public GameSceneLightMessage[] Lights { get; set; }`

Gets or sets visible light sources on the active elevation slice (static scene features).

#### `public GameLootDropMessage[] Loot { get; set; }`

Gets or sets unclaimed loot drops in the current scene.

#### `public int LowestZ { get; set; }`

Gets or sets the lowest elevation layer Z in the active local scene.

#### `public SceneMerchantSnapshotMessage[] Merchants { get; set; }`

Gets or sets merchants present in the current scene.

#### `public SceneNpcSnapshotMessage[] Npcs { get; set; }`

Gets or sets NPCs present in the current scene.

#### `public OverlandCoordinateMessage? OverlandPosition { get; set; }`

Gets or sets current overland position when the session is procedural.

#### `public bool PartyAllIncapacitated { get; set; }`

Gets or sets whether no active-party member can act (all dead or at 0 HP).

#### `public bool PartyDefeated { get; set; }`

Gets or sets whether all active-party members are dead (party defeated).

#### `public GamePendingSharedTimeActionMessage? PendingSharedTimeAction { get; set; }`

Gets or sets the pending shared-time action vote, if any.

#### `public PendingTravelMessage? PendingTravel { get; set; }`

Gets or sets pending interrupted overland travel summary, if any.

#### `public SceneProjectionMode ProjectionMode { get; set; }`

Gets or sets the server-side projection mode used to build this snapshot.

#### `public string[] RecentLog { get; set; }`

Gets or sets recent shared session event log lines.

#### `public GameRestStatusMessage? Rest { get; set; }`

Gets or sets server-authoritative rest state and Long Rest cooldown metadata.

#### `public GameRuleVariantsMessage RuleVariants { get; set; }`

Gets or sets active session rule/world variants.

#### `public string SceneDescription { get; set; }`

Gets or sets scene description.

#### `public string? SceneId { get; set; }`

Gets or sets scene id.

#### `public string SceneName { get; set; }`

Gets or sets scene display name.

#### `public GameSessionParticipantMessage[] SessionParticipants { get; set; }`

Gets or sets session participants with roles and presence status.

#### `public string[] TerrainCodes { get; set; }`

Gets or sets active-slice terrain movement codes per row ('.' normal, '~' difficult, '#' blocked).

#### `public string[] TerrainRows { get; set; }`

Gets or sets terrain rows.

#### `public GameTrackedQuestMessage? TrackedQuest { get; set; }`

Gets or sets server-computed tracked quest guidance summary, if any.

#### `public GameTrapSnapshotMessage[] Traps { get; set; }`

Gets or sets scene trap states.

#### `public SceneVerticalConnectorSnapshotMessage[] VerticalConnectors { get; set; }`

Gets or sets vertical connectors visible on the active layer (or all layers in `Full3D`).

#### `public GameViewMode ViewMode { get; set; }`

Gets or sets current view mode (Overland or LocalScene).

#### `public int Width { get; set; }`

Gets or sets scene width.

## `GameSpellOptionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Summary of one spell for UI spell pickers and spellbooks.

### Constructors

#### `public GameSpellOptionMessage()`

### Properties

#### `public string? AreaShape { get; set; }`

Gets or sets the area shape when the spell targets an area.

#### `public int? AreaSizeFeet { get; set; }`

Gets or sets the area size in feet when the spell targets an area.

#### `public string CastingTime { get; set; }`

Gets or sets casting time summary.

#### `public string Components { get; set; }`

Gets or sets spell components summary (e.g. V, S, M).

#### `public bool Concentration { get; set; }`

Gets or sets whether this spell requires Concentration.

#### `public string Description { get; set; }`

Gets or sets full spell description.

#### `public string Duration { get; set; }`

Gets or sets spell duration summary.

#### `public bool IsPrepared { get; set; }`

Gets or sets whether this spell is currently prepared/readied (always true for cantrips).

#### `public int Level { get; set; }`

Gets or sets spell level (0 = cantrip).

#### `public int? MaxTargets { get; set; }`

Gets or sets the maximum number of targets for multi-target spells, when capped.

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public string Range { get; set; }`

Gets or sets spell range summary.

#### `public int? RangeFeet { get; set; }`

Gets or sets the maximum combat range in feet when numerically bounded (Self=0).

#### `public string RangeKind { get; set; }`

Gets or sets the spell range kind (Self, Touch, Feet, Miles, Sight, Unlimited, Special).

#### `public bool Ritual { get; set; }`

Gets or sets whether this spell can be cast as a Ritual.

#### `public string School { get; set; }`

Gets or sets spell school display name.

#### `public string SpellId { get; set; }`

Gets or sets spell content id.

#### `public string TargetingKind { get; set; }`

Gets or sets the spell targeting kind (Self, SingleCreature, MultipleCreatures, Area, Touch, Object, Location).

#### `public bool TargetsSelfOrAlly { get; set; }`

Gets or sets whether the spell targets self or heals an ally.

#### `public bool Unsupported { get; set; }`

Gets or sets whether the spell is marked unsupported by content metadata.

#### `public string? UnsupportedReason { get; set; }`

Gets or sets the reason the spell is unsupported.

## `GameTrackedQuestMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Compact tracked-quest guidance summary embedded in game snapshots.

### Constructors

#### `public GameTrackedQuestMessage()`

### Properties

#### `public QuestLocationMessage? Location { get; set; }`

Gets or sets resolved primary location, when available.

#### `public string Name { get; set; }`

Gets or sets quest title.

#### `public string ObjectiveText { get; set; }`

Gets or sets first incomplete required objective text with progress, when present.

#### `public string QuestId { get; set; }`

Gets or sets quest id.

#### `public string StageName { get; set; }`

Gets or sets current stage name.

#### `public string Status { get; set; }`

Gets or sets current quest status.

## `GameTrapSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Trap runtime snapshot for game clients.

### Constructors

#### `public GameTrapSnapshotMessage()`

### Properties

#### `public bool Detected { get; set; }`

Gets or sets whether the trap has been detected.

#### `public int DisarmDC { get; set; }`

Gets or sets disarm DC.

#### `public string DisarmSkill { get; set; }`

Gets or sets disarm skill expression.

#### `public bool Disarmed { get; set; }`

Gets or sets whether the trap has been disarmed.

#### `public string Name { get; set; }`

Gets or sets trap name.

#### `public string TrapId { get; set; }`

Gets or sets trap id.

#### `public bool Triggered { get; set; }`

Gets or sets whether the trap has been triggered.

#### `public int X { get; set; }`

Gets or sets grid x coordinate (-1 when unplaced).

#### `public int Y { get; set; }`

Gets or sets grid y coordinate (-1 when unplaced).

#### `public int Z { get; set; }`

Gets or sets vertical elevation layer Z.

## `GameViewMode`

- **Assembly:** `Engine.Protocol`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Top-level view mode of a game session.

### Values

#### `Overland = 0`

Party is on the overland map.

#### `LocalScene = 1`

Party is inside a local tactical scene.

## `GameWeaponMasteryOptionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Option summary for a Weapon Mastery swap picker.

### Constructors

#### `public GameWeaponMasteryOptionMessage()`

### Properties

#### `public string ItemId { get; set; }`

Gets or sets weapon content id.

#### `public string MasteryProperty { get; set; }`

Gets or sets mastery property display label.

#### `public string Name { get; set; }`

Gets or sets weapon display name.

## `GetCharacterDetailRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request detailed sheet and inventory for a character.

### Constructors

#### `public GetCharacterDetailRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id; defaults to the controlled character.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetFactionsAndBountyRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to view faction reputations and local jurisdiction law/bounty status.

### Constructors

#### `public GetFactionsAndBountyRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetGameChatRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request fetching visible in-game chat history.

### Constructors

#### `public GetGameChatRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetGameSnapshotRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request the authoritative snapshot for a running game.

### Constructors

#### `public GetGameSnapshotRequest()`

### Properties

#### `public int? ActiveZ { get; set; }`

Gets or sets optional vertical elevation layer Z to project (defaults to the controlled character's Z).

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public SceneProjectionMode ProjectionMode { get; set; }`

Gets or sets the requested server-side scene projection mode.

## `GetLevelUpOptionsRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request server-computed options for the character's pending level-up.

### Constructors

#### `public GetLevelUpOptionsRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetLobbyStateRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request fetching the latest state of a lobby.

### Constructors

#### `public GetLobbyStateRequest()`

### Properties

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetMerchantInventoryRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to inspect a merchant's stock, buy/sell prices, and services.

### Constructors

#### `public GetMerchantInventoryRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string MerchantId { get; set; }`

Gets or sets merchant id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetOverlandMapRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request the current fog-of-war-filtered overland map snapshot.

### Constructors

#### `public GetOverlandMapRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetPickpocketOptionsRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request nearby pickpocket targets and their stealable contents.

### Constructors

#### `public GetPickpocketOptionsRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetQuestJournalRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to fetch the party's quest journal.

### Constructors

#### `public GetQuestJournalRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetRunDiagnosticsRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Read-only request for playtest inspection diagnostics (safe for players and spectators; master-seed fields are host-gated).

### Constructors

#### `public GetRunDiagnosticsRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `GetVaultCharacterRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request getting a vault character metadata/snapshot reference.

### Constructors

#### `public GetVaultCharacterRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets vault character id.

#### `public int? Version { get; set; }`

Gets or sets optional version.

## `HandshakeCodec`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public static class`

Hand-written, frozen MessagePack handshake codec outside the evolving DTO catalog.

### Methods

#### `public static HandshakeDecodeResult Decode(byte[] payload)`

Decodes a frozen handshake map without using the DTO reflection catalog.

**Parameters:**

- `payload` (`byte[]`): Unframed handshake payload bytes.

**Returns:** Decode result with typed message or failure status.

#### `public static byte[] Encode(HandshakeMessage message)`

Encodes a frozen handshake message as a string-keyed MessagePack map.

**Parameters:**

- `message` (`HandshakeMessage`): Hello, welcome, or rejected message.

**Returns:** Unframed handshake payload bytes.

## `HandshakeDecodeResult`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Result of decoding a first handshake frame.

### Properties

#### `public string? Error { get; }`

Gets a safe diagnostic error when decoding failed.

#### `public HandshakeMessage? Message { get; }`

Gets decoded message when `Status` is `Success`.

#### `public int? ReceivedBootstrapVersion { get; }`

Gets the received bootstrap version when `Status` is `UnsupportedBootstrapVersion`.

#### `public HandshakeDecodeStatus Status { get; }`

Gets decode status.

## `HandshakeDecodeStatus`

- **Assembly:** `Engine.Protocol`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Decode status for a first handshake frame.

### Values

#### `Success = 0`

The frame decoded as a valid frozen handshake message.

#### `HandshakeRequired = 1`

The frame is a normal WireMessage array; a handshake is required first.

#### `Malformed = 2`

The frame was not a structurally valid handshake message.

#### `TooLarge = 3`

The frame exceeded the frozen handshake size cap.

#### `UnsupportedBootstrapVersion = 4`

The frame declared a bootstrap version other than the supported v1.

## `HandshakeErrorCodes`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public static class`

Machine-readable protocol handshake rejection and client failure codes.

### Fields

#### `public const string HandshakeFailed = "handshake_failed"`

Client-side code for an unsuccessful handshake response or connection close.

#### `public const string HandshakeRequired = "handshake_required"`

A normal protocol frame arrived before the handshake completed.

#### `public const string HandshakeTimeout = "handshake_timeout"`

The first handshake frame did not arrive within the handshake timeout.

#### `public const string HandshakeTooLarge = "handshake_too_large"`

The handshake frame declared a size above the handshake cap.

#### `public const string LegacyServerResponse = "legacy_server_response"`

Client-side code when a server responds with normal protocol traffic instead of a handshake.

#### `public const string MalformedHandshake = "malformed_handshake"`

The first handshake frame was malformed or violated the frozen schema.

#### `public const string ProtocolRevisionMismatch = "protocol_revision_mismatch"`

Client and server protocol revisions differ.

#### `public const string ProtocolSchemaMismatch = "protocol_schema_mismatch"`

Client and server schema fingerprints differ.

#### `public const string UnsupportedBootstrapVersion = "unsupported_bootstrap_version"`

The peer used an unsupported handshake bootstrap version.

## `HandshakeHello`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`
- **Base type:** `HandshakeMessage`

Client first-frame handshake hello.

### Constructors

#### `public HandshakeHello()`

### Properties

#### `public Dictionary<string, string> Capabilities { get; set; }`

Gets or sets optional lowercase capability tokens advertised by the client.

#### `public string ClientKind { get; set; }`

Gets or sets the client kind token (for example `tui`).

#### `public string ClientName { get; set; }`

Gets or sets the human-readable client name.

#### `public string ClientVersion { get; set; }`

Gets or sets the diagnostic client application version.

#### `public string Kind { get; }`

_Documentation inherited from a base type or interface._

#### `public int ProtocolRevision { get; set; }`

Gets or sets the client's protocol revision.

#### `public string SchemaFingerprint { get; set; }`

Gets or sets the client's lowercase-hex protocol schema fingerprint.

## `HandshakeMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public abstract class`

Base type for frozen handshake map messages.

### Properties

#### `public abstract string Kind { get; }`

Gets the frozen handshake kind identifier.

## `HandshakeProtocol`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public static class`

Frozen protocol handshake constants, bounds, and helpers.

### Methods

#### `public static string SanitizeForLog(string? value, int maxLength)`

Returns a bounded, control-character-free string suitable for logs.

**Parameters:**

- `value` (`string?`): Untrusted or diagnostic text.
- `maxLength` (`int`): Maximum output length.

**Returns:** Sanitized text.

### Fields

#### `public const int BootstrapVersion = 1`

Current frozen handshake bootstrap version.

#### `public static readonly TimeSpan DefaultTimeout`

Default time allowed for the first handshake frame.

#### `public const string HelloKind = "hello"`

Handshake message kind for the client first frame.

#### `public const string Magic = "3drpg.handshake"`

Handshake map magic string.

#### `public const int MaxCapabilityEntries = 32`

Maximum capabilities map entries.

#### `public const int MaxCapabilityTokenLength = 128`

Maximum capability token length.

#### `public const int MaxCapabilityValueLength = 256`

Maximum capability value length.

#### `public const int MaxClientKindLength = 32`

Maximum client kind token length.

#### `public const int MaxClientNameLength = 80`

Maximum client name length.

#### `public const int MaxClientVersionLength = 64`

Maximum client version length.

#### `public const int MaxErrorCodeLength = 64`

Maximum rejection/error code token length.

#### `public const int MaxFrameBytes = 65536`

Maximum handshake frame payload size in bytes (64 KiB).

#### `public const string MaxFrameBytesLimitKey = "maxFrameBytes"`

Gets the standard server limit key for the normal post-handshake frame cap.

#### `public const int MaxLimitEntries = 32`

Maximum limits map entries.

#### `public const int MaxMapEntries = 256`

Maximum top-level map entries accepted in a handshake frame.

#### `public const int MaxRejectionMessageLength = 512`

Maximum rejection message length.

#### `public const int MaxServerVersionLength = 64`

Maximum server version length.

#### `public const string RejectedKind = "rejected"`

Handshake message kind for a server rejection.

#### `public const string WelcomeKind = "welcome"`

Handshake message kind for an accepted server reply.

## `HandshakeRejected`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`
- **Base type:** `HandshakeMessage`

Server handshake rejection with machine-readable code, diagnostics, and expected/received values.

### Constructors

#### `public HandshakeRejected()`

### Properties

#### `public string Code { get; set; }`

Gets or sets the machine-readable rejection code.

#### `public int? ExpectedProtocolRevision { get; set; }`

Gets or sets the server's expected protocol revision when applicable.

#### `public string? ExpectedSchemaFingerprint { get; set; }`

Gets or sets the server's expected schema fingerprint when applicable.

#### `public string Kind { get; }`

_Documentation inherited from a base type or interface._

#### `public string Message { get; set; }`

Gets or sets the human-readable, actionable rejection message.

#### `public int? ReceivedProtocolRevision { get; set; }`

Gets or sets the client's received protocol revision when applicable.

#### `public string? ReceivedSchemaFingerprint { get; set; }`

Gets or sets the client's received schema fingerprint when applicable.

#### `public string ServerVersion { get; set; }`

Gets or sets the diagnostic server application version.

## `HandshakeWelcome`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`
- **Base type:** `HandshakeMessage`

Server accepted-reply handshake welcome.

### Constructors

#### `public HandshakeWelcome()`

### Properties

#### `public Dictionary<string, string> Capabilities { get; set; }`

Gets or sets optional lowercase capability tokens advertised by the server.

#### `public string Kind { get; }`

_Documentation inherited from a base type or interface._

#### `public Dictionary<string, long> Limits { get; set; }`

Gets or sets optional named integer limits (for example `maxFrameBytes`).

#### `public int ProtocolRevision { get; set; }`

Gets or sets the server's protocol revision.

#### `public string SchemaFingerprint { get; set; }`

Gets or sets the server's lowercase-hex protocol schema fingerprint.

#### `public string ServerVersion { get; set; }`

Gets or sets the diagnostic server application version.

## `ImportContentPackRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Host/admin request to import a .3drpgpack archive into the server Pack Registry.

### Constructors

#### `public ImportContentPackRequest()`

### Properties

#### `public byte[] ArchiveBytes { get; set; }`

Gets or sets raw .3drpgpack ZIP bytes.

#### `public string FileName { get; set; }`

Gets or sets source file name (must end with .3drpgpack).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ImportContentPackResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response to importing a .3drpgpack archive.

### Constructors

#### `public ImportContentPackResponse()`

### Properties

#### `public string? Code { get; set; }`

Gets or sets structured error code when failed.

#### `public string Message { get; set; }`

Gets or sets human-readable status or error message.

#### `public ContentPackSummaryMessage? Pack { get; set; }`

Gets or sets imported pack summary when successful.

#### `public bool Success { get; set; }`

Gets or sets whether import succeeded.

#### `public string[] Warnings { get; set; }`

Gets or sets any non-blocking warnings.

## `ImportVaultCharacterRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request importing a vault character as a campaign-local copy.

### Constructors

#### `public ImportVaultCharacterRequest()`

### Properties

#### `public Guid CampaignCharacterId { get; set; }`

Gets or sets new campaign-local character id.

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets vault character id.

#### `public int? Version { get; set; }`

Gets or sets optional source version.

## `ImportVaultCharacterResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response confirming vault character import.

### Constructors

#### `public ImportVaultCharacterResponse()`

### Properties

#### `public int BaseVersion { get; set; }`

Gets or sets recorded base version.

#### `public Guid CampaignCharacterId { get; set; }`

Gets or sets campaign-local character id.

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets source vault character id.

## `InsertIntoContainerRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request moving an inventory item into a container.

### Constructors

#### `public InsertIntoContainerRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id.

#### `public string ContainerEntryId { get; set; }`

Gets or sets container entry id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string ItemEntryId { get; set; }`

Gets or sets item entry id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int Quantity { get; set; }`

Gets or sets quantity to move.

## `InviteToLobbyRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request inviting a player to a lobby.

### Constructors

#### `public InviteToLobbyRequest()`

### Properties

#### `public Guid InviteeId { get; set; }`

Gets or sets invitee player id.

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets inviter player id.

## `JoinLobbyRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request joining a lobby by id or code.

### Constructors

#### `public JoinLobbyRequest()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public string? JoinCode { get; set; }`

Gets or sets optional join code.

#### `public Guid? LobbyId { get; set; }`

Gets or sets optional lobby id.

#### `public string? Password { get; set; }`

Gets or sets optional password.

#### `public Guid PlayerId { get; set; }`

Gets or sets joining player id.

#### `public int Role { get; set; }`

Gets or sets LobbyRole int value.

## `JurisdictionStatusMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One jurisdiction law/bounty summary.

### Constructors

#### `public JurisdictionStatusMessage()`

### Properties

#### `public int BountyCopper { get; set; }`

Gets or sets current bounty in copper pieces.

#### `public int Heat { get; set; }`

Gets or sets current heat.

#### `public string JurisdictionId { get; set; }`

Gets or sets jurisdiction id.

#### `public string Name { get; set; }`

Gets or sets jurisdiction name.

#### `public string WantedTier { get; set; }`

Gets or sets wanted tier name.

## `KickLobbyMemberRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request kicking a lobby member.

### Constructors

#### `public KickLobbyMemberRequest()`

### Properties

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets host id.

#### `public Guid TargetPlayerId { get; set; }`

Gets or sets target member id.

## `LeaveGameRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request leaving an in-progress game session.

### Constructors

#### `public LeaveGameRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets leaving player id.

#### `public bool SkipSave { get; set; }`

Gets or sets whether ending the session should skip flushing pending autosaves and syncing vault characters.

## `LeaveGameResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response confirming a player left a game session.

### Constructors

#### `public LeaveGameResponse()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string Message { get; set; }`

Gets or sets result message.

#### `public bool SessionEnded { get; set; }`

Gets or sets whether this leave ended the session (last participant).

#### `public bool Success { get; set; }`

Gets or sets whether leave succeeded.

## `LeaveLobbyRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request leaving a lobby.

### Constructors

#### `public LeaveLobbyRequest()`

### Properties

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `LevelUpAbilityOptionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Ability option available for ASI/feat ability increases.

### Constructors

#### `public LevelUpAbilityOptionMessage()`

### Properties

#### `public string Ability { get; set; }`

Gets or sets ability name.

#### `public int Cap { get; set; }`

Gets or sets cap for the step.

#### `public int CurrentScore { get; set; }`

Gets or sets current ability score.

## `LevelUpCharacterRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request committing a level-up with the player's choices.

### Constructors

#### `public LevelUpCharacterRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public LevelUpSelectionMessage Selection { get; set; }`

Gets or sets level-up selection.

## `LevelUpChoiceGroupMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One ordered choice group required for a level-up.

### Constructors

#### `public LevelUpChoiceGroupMessage()`

### Properties

#### `public string Key { get; set; }`

Gets or sets choice group key.

#### `public int Kind { get; set; }`

Gets or sets LevelUpChoiceKind integer value.

#### `public int MaxPicks { get; set; }`

Gets or sets maximum picks allowed.

#### `public int MinPicks { get; set; }`

Gets or sets minimum picks required.

#### `public LevelUpChoiceOptionMessage[] Options { get; set; }`

Gets or sets selectable options.

#### `public string Prompt { get; set; }`

Gets or sets prompt text.

#### `public string Title { get; set; }`

Gets or sets display title.

## `LevelUpChoiceKind`

- **Assembly:** `Engine.Protocol`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of a level-up choice step.

### Values

#### `HitPointGain = 0`

Fixed-average or rolled Hit Point gain.

#### `Subclass = 1`

Subclass selection.

#### `AbilityScoreIncreaseOrFeat = 2`

Ability Score Improvement or feat selection.

#### `FeatureChoice = 3`

Generic feature choice.

#### `Cantrips = 4`

New cantrips.

#### `PreparedSpells = 5`

New prepared/known spells.

#### `Spellbook = 6`

New spellbook additions.

#### `Invocations = 7`

New invocations.

#### `OptionSubChoice = 8`

Option-scoped sub-choice step.

## `LevelUpChoiceOptionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One selectable option in a level-up choice group.

### Constructors

#### `public LevelUpChoiceOptionMessage()`

### Properties

#### `public string Description { get; set; }`

Gets or sets display description.

#### `public string Id { get; set; }`

Gets or sets option id.

#### `public string Label { get; set; }`

Gets or sets display label.

#### `public Dictionary<string, string>? Metadata { get; set; }`

Gets or sets optional metadata.

## `LevelUpChosenFeatureMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

A chosen feature selection in a preview.

### Constructors

#### `public LevelUpChosenFeatureMessage()`

### Properties

#### `public string FeatureName { get; set; }`

Gets or sets feature name.

#### `public bool GrantsExpertise { get; set; }`

Gets or sets whether the choice grants Expertise.

#### `public string GroupKey { get; set; }`

Gets or sets choice group key.

#### `public string OptionId { get; set; }`

Gets or sets chosen option id.

#### `public string OptionLabel { get; set; }`

Gets or sets chosen option label.

## `LevelUpOptionsResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response carrying level-up options for the pending level.

### Constructors

#### `public LevelUpOptionsResponse()`

### Properties

#### `public LevelUpAbilityOptionMessage[] AbilityOptions { get; set; }`

Gets or sets ability options for ASI/feat ability selection.

#### `public Guid CharacterId { get; set; }`

Gets or sets character id.

#### `public string CharacterName { get; set; }`

Gets or sets character name.

#### `public string ClassId { get; set; }`

Gets or sets class id.

#### `public string ClassName { get; set; }`

Gets or sets class display name.

#### `public int ConstitutionModifier { get; set; }`

Gets or sets Constitution modifier.

#### `public int CurrentLevel { get; set; }`

Gets or sets current total level.

#### `public int FixedAverageHpGain { get; set; }`

Gets or sets fixed average HP gain.

#### `public int HitDie { get; set; }`

Gets or sets class hit die size.

#### `public int MaxRolledHpGain { get; set; }`

Gets or sets maximum rolled HP gain.

#### `public int MinRolledHpGain { get; set; }`

Gets or sets minimum rolled HP gain.

#### `public int NextLevel { get; set; }`

Gets or sets next total level.

#### `public LevelUpChoiceGroupMessage[] PendingGroups { get; set; }`

Gets or sets ordered required choice groups.

#### `public int PendingLevelUps { get; set; }`

Gets or sets remaining pending level-ups.

#### `public string[] SkippedChoiceNotes { get; set; }`

Gets or sets explicit notes for skipped unsupported choice kinds.

## `LevelUpPreviewMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Display-ready preview of applying the current level-up draft.

### Constructors

#### `public LevelUpPreviewMessage()`

### Properties

#### `public Dictionary<string, int> AbilityScoresAfter { get; set; }`

Gets or sets ability scores after level-up by ability name.

#### `public Dictionary<string, int> AbilityScoresBefore { get; set; }`

Gets or sets ability scores before level-up by ability name.

#### `public LevelUpChosenFeatureMessage[] ChosenFeatures { get; set; }`

Gets or sets chosen feature selections.

#### `public string? FeatAbilityIncrease { get; set; }`

Gets or sets chosen feat ability increase ability name.

#### `public string? FeatId { get; set; }`

Gets or sets chosen feat id.

#### `public string? FeatName { get; set; }`

Gets or sets chosen feat display name.

#### `public int HpGainMax { get; set; }`

Gets or sets maximum HP gain.

#### `public int HpGainMin { get; set; }`

Gets or sets minimum HP gain.

#### `public int MaxHpAfterMax { get; set; }`

Gets or sets maximum resulting maximum HP.

#### `public int MaxHpAfterMin { get; set; }`

Gets or sets minimum resulting maximum HP.

#### `public int MaxHpBefore { get; set; }`

Gets or sets maximum HP before level-up.

#### `public Dictionary<int, int> MaxSpellSlotsAfter { get; set; }`

Gets or sets maximum spell slots after level-up.

#### `public Dictionary<int, int> MaxSpellSlotsBefore { get; set; }`

Gets or sets maximum spell slots before level-up.

#### `public string[] NewCantripNames { get; set; }`

Gets or sets newly learned cantrip names.

#### `public string[] NewFeatureNames { get; set; }`

Gets or sets newly unlocked feature names.

#### `public string[] NewInvocationNames { get; set; }`

Gets or sets newly gained invocation ids.

#### `public string[] NewPreparedSpellNames { get; set; }`

Gets or sets newly prepared/known spell names.

#### `public string[] NewSpellbookSpellNames { get; set; }`

Gets or sets newly added spellbook spell names.

#### `public bool RolledHp { get; set; }`

Gets or sets whether the previewed HP gain uses a rolled range.

#### `public Dictionary<int, int> SpellSlotsAfter { get; set; }`

Gets or sets remaining spell slots after level-up.

#### `public Dictionary<int, int> SpellSlotsBefore { get; set; }`

Gets or sets remaining spell slots before level-up.

#### `public string? SubclassId { get; set; }`

Gets or sets chosen/current subclass id.

#### `public string? SubclassName { get; set; }`

Gets or sets chosen/current subclass display name.

## `LevelUpPreviewResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response to a preview request.

### Constructors

#### `public LevelUpPreviewResponse()`

### Properties

#### `public bool CanCommit { get; set; }`

Gets or sets whether the draft can be committed.

#### `public LevelUpValidationErrorMessage[] Errors { get; set; }`

Gets or sets validation errors.

#### `public LevelUpChoiceGroupMessage[] PendingGroups { get; set; }`

Gets or sets remaining required choice groups.

#### `public LevelUpPreviewMessage Preview { get; set; }`

Gets or sets best-effort preview.

#### `public string[] SkippedChoiceNotes { get; set; }`

Gets or sets explicit notes for skipped unsupported choice kinds.

## `LevelUpSelectionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Client level-up draft/commit selection shared by preview and commit requests.

### Constructors

#### `public LevelUpSelectionMessage()`

### Properties

#### `public Dictionary<string, int>? AbilityScoreIncreases { get; set; }`

Gets or sets ASI ability score increases keyed by ability name.

#### `public string[]? CantripChoices { get; set; }`

Gets or sets new cantrip ids.

#### `public string? FeatAbilityIncrease { get; set; }`

Gets or sets selected feat ability increase ability name.

#### `public string? FeatId { get; set; }`

Gets or sets selected feat id.

#### `public Dictionary<string, string[]>? FeatureChoices { get; set; }`

Gets or sets feature choice selections keyed by choice group key.

#### `public int? HitPointGainMode { get; set; }`

Gets or sets Hit Point gain mode (0 = FixedAverage, 1 = Rolled) when selected.

#### `public string[]? InvocationChoices { get; set; }`

Gets or sets new invocation ids.

#### `public string[]? PreparedSpellChoices { get; set; }`

Gets or sets new prepared/known spell ids.

#### `public string[]? SpellbookChoices { get; set; }`

Gets or sets new spellbook spell ids.

#### `public Dictionary<string, string[]>? SubChoices { get; set; }`

Gets or sets option-scoped sub-choice selections keyed by canonical sub-choice key.

#### `public string? SubclassId { get; set; }`

Gets or sets selected subclass id.

## `LevelUpValidationErrorMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Structured validation error for a level-up draft.

### Constructors

#### `public LevelUpValidationErrorMessage()`

### Properties

#### `public string Code { get; set; }`

Gets or sets error code.

#### `public string? GroupKey { get; set; }`

Gets or sets optional choice group key.

#### `public string Message { get; set; }`

Gets or sets human-readable message.

## `ListContentPacksRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to list installed Content Packs from the server Pack Registry.

### Constructors

#### `public ListContentPacksRequest()`

### Properties

#### `public string? CompatibleWithCampaignId { get; set; }`

Gets or sets optional campaign or generator pack id to filter compatible Mod packs.

#### `public string? KindFilter { get; set; }`

Gets or sets optional kind filter ("base", "campaign", "mod", or null for all).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ListContentPacksResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response listing installed Content Packs and configured storage paths.

### Constructors

#### `public ListContentPacksResponse()`

### Properties

#### `public string DataDirectory { get; set; }`

Gets or sets active data root directory.

#### `public string ExportsDirectory { get; set; }`

Gets or sets active procedural world exports directory.

#### `public ContentPackSummaryMessage[] Packs { get; set; }`

Gets or sets installed packs.

#### `public string PacksDirectory { get; set; }`

Gets or sets active user packs directory.

#### `public string SavesDirectory { get; set; }`

Gets or sets active saves directory.

## `ListFriendsRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request listing friends and friend-visible presence.

### Constructors

#### `public ListFriendsRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `ListOrphanedSavesRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request listing legacy/orphaned save files that are hidden from owned save lists.

### Constructors

#### `public ListOrphanedSavesRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ListPendingFriendRequestsRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request listing incoming pending friend requests with requester details.

### Constructors

#### `public ListPendingFriendRequestsRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `ListPublicLobbiesRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request listing joinable public lobbies.

### Constructors

#### `public ListPublicLobbiesRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ListRecoverableVaultCharactersRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request listing unlinked or missing-vault campaign characters that can be restored into the Vault.

### Constructors

#### `public ListRecoverableVaultCharactersRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

## `ListRecoverableVaultCharactersResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response listing recoverable campaign characters.

### Constructors

#### `public ListRecoverableVaultCharactersResponse()`

### Properties

#### `public RecoverableVaultCharacterMessage[] Candidates { get; set; }`

Gets or sets recoverable candidates.

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

## `ListSavesRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Host request listing save slots.

### Constructors

#### `public ListSavesRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ListVaultCharactersRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request listing a player's vault characters.

### Constructors

#### `public ListVaultCharactersRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `LoadGameRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Host request to load a save slot.

### Constructors

#### `public LoadGameRequest()`

### Properties

#### `public bool ConfirmModChanges { get; set; }`

Gets or sets explicit host confirmation when modifying active mods on load.

#### `public int GenerationIndex { get; set; }`

Gets or sets the zero-based snapshot generation index to load (0/newest = latest; older generations are checkpoints).

#### `public string[]? OverrideModPackIds { get; set; }`

Gets or sets optional override mod pack ids (when adding or removing unreferenced mods).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public bool ResumeAsLobby { get; set; }`

Gets or sets whether to open a Co-op Resume Lobby instead of launching immediately.

#### `public string SaveId { get; set; }`

Gets or sets save slot id.

#### `public bool UsePreviousGeneration { get; set; }`

Gets or sets whether to restore the previous snapshot generation (pre-combat/checkpoint recovery).

## `LobbyChatMessageEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server-stamped lobby chat event.

### Constructors

#### `public LobbyChatMessageEvent()`

### Properties

#### `public int Channel { get; set; }`

Gets or sets channel int value.

#### `public long GameElapsedSeconds { get; set; }`

Gets or sets game elapsed seconds.

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid MessageId { get; set; }`

Gets or sets message id.

#### `public Guid SenderId { get; set; }`

Gets or sets sender player id.

#### `public string SenderName { get; set; }`

Gets or sets sender display name.

#### `public int SenderRole { get; set; }`

Gets or sets sender role int value.

#### `public string Text { get; set; }`

Gets or sets sanitized text.

#### `public long TimestampUtcTicks { get; set; }`

Gets or sets server UTC timestamp ticks.

## `LobbyChatRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request sending a lobby chat message.

### Constructors

#### `public LobbyChatRequest()`

### Properties

#### `public int Channel { get; set; }`

Gets or sets channel int value.

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets sender player id.

#### `public string Text { get; set; }`

Gets or sets message text.

## `LobbyClosedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server event indicating lobby closed.

### Constructors

#### `public LobbyClosedEvent()`

### Properties

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

## `LobbyErrorEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Structured lobby/friends/vault error event.

### Constructors

#### `public LobbyErrorEvent()`

### Properties

#### `public string Code { get; set; }`

Gets or sets error code.

#### `public string Message { get; set; }`

Gets or sets error message.

## `LobbyMemberMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Lobby member DTO.

### Constructors

#### `public LobbyMemberMessage()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public Guid? FollowCharacterId { get; set; }`

Gets or sets spectator follow target character id.

#### `public bool IsHost { get; set; }`

Gets or sets host flag.

#### `public bool IsOnline { get; set; }`

Gets or sets online flag.

#### `public bool IsReady { get; set; }`

Gets or sets readiness.

#### `public int JoinOrder { get; set; }`

Gets or sets join order.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public GamePresenceStatus PresenceStatus { get; set; }`

Gets or sets presence status (Online/Away/Disconnected).

#### `public int Role { get; set; }`

Gets or sets LobbyRole int value.

#### `public string? StagedCharacterClassId { get; set; }`

Gets or sets staged character class id.

#### `public Guid? StagedCharacterId { get; set; }`

Gets or sets staged character id.

#### `public int? StagedCharacterLevel { get; set; }`

Gets or sets staged character level.

#### `public string? StagedCharacterName { get; set; }`

Gets or sets staged character display name.

#### `public string? StagedCharacterSpeciesId { get; set; }`

Gets or sets staged character species id.

## `LobbySettingsMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Lobby settings DTO.

### Constructors

#### `public LobbySettingsMessage()`

### Properties

#### `public bool EncumbranceVariant { get; set; }`

Gets or sets encumbrance variant flag.

#### `public int MaxPlayers { get; set; }`

Gets or sets max Players.

#### `public int MaxSpectators { get; set; }`

Gets or sets max Spectators.

#### `public bool MilestoneLeveling { get; set; }`

Gets or sets milestone leveling flag.

#### `public bool MulticlassingEnabled { get; set; }`

Gets or sets multiclassing variant flag.

#### `public string Name { get; set; }`

Gets or sets lobby name.

#### `public string? Password { get; set; }`

Gets or sets optional password.

#### `public string? ResumeSaveId { get; set; }`

Gets or sets optional save id when this lobby is a Co-op Resume Lobby.

#### `public string? SceneId { get; set; }`

Gets or sets optional scene id.

#### `public int Visibility { get; set; }`

Gets or sets LobbyVisibility int value.

#### `public bool WeightlessCoins { get; set; }`

Gets or sets weightless coins variant flag.

#### `public WorldCreationSettingsMessage WorldCreation { get; set; }`

Gets or sets nested world/pack creation settings.

## `LobbyStartedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server event indicating lobby started and transitioned to game session.

### Constructors

#### `public LobbyStartedEvent()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets created/restored game id.

#### `public LobbyStateMessage Lobby { get; set; }`

Gets or sets lobby state.

#### `public string SaveId { get; set; }`

Gets or sets save slot id.

## `LobbyStateMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Full lobby state DTO.

### Constructors

#### `public LobbyStateMessage()`

### Properties

#### `public Guid? ActiveGameId { get; set; }`

Gets or sets active game id when the lobby is in game.

#### `public string JoinCode { get; set; }`

Gets or sets join code.

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public LobbyMemberMessage[] Members { get; set; }`

Gets or sets members.

#### `public LobbyChatMessageEvent[] RecentChat { get; set; }`

Gets or sets recent visible lobby chat messages.

#### `public LobbySettingsMessage Settings { get; set; }`

Gets or sets settings.

#### `public int Status { get; set; }`

Gets or sets LobbyStatus int value.

## `LobbyStateUpdatedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server lobby state update event/response.

### Constructors

#### `public LobbyStateUpdatedEvent()`

### Properties

#### `public LobbyStateMessage Lobby { get; set; }`

Gets or sets lobby state.

## `MerchantBuybackItemMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One previously sold item available to buy back from a merchant.

### Constructors

#### `public MerchantBuybackItemMessage()`

### Properties

#### `public string BuybackId { get; set; }`

Gets or sets buyback ledger entry id.

#### `public int Charges { get; set; }`

Gets or sets preserved charges of the sold item.

#### `public GameItemDetailMessage? Detail { get; set; }`

Gets or sets server-derived item detail for inspection and comparison.

#### `public string ItemId { get; set; }`

Gets or sets item id.

#### `public string Name { get; set; }`

Gets or sets item name.

#### `public int Quantity { get; set; }`

Gets or sets available quantity.

#### `public int UnitPriceCopper { get; set; }`

Gets or sets buyback price per unit in copper pieces.

## `MerchantInventoryResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response describing a merchant's inventory, services, and player coin balance.

### Constructors

#### `public MerchantInventoryResponse()`

### Properties

#### `public MerchantBuybackItemMessage[] Buyback { get; set; }`

Gets or sets previously sold items available to buy back.

#### `public string Description { get; set; }`

Gets or sets merchant description.

#### `public int MerchantCopper { get; set; }`

Gets or sets merchant available copper pieces.

#### `public string MerchantId { get; set; }`

Gets or sets merchant id.

#### `public string MerchantName { get; set; }`

Gets or sets merchant display name.

#### `public int PlayerCopper { get; set; }`

Gets or sets player available copper pieces.

#### `public GameCharacterDetailResponse? PlayerDetail { get; set; }`

Gets or sets the shopping character's fresh detail for comparison and affordability.

#### `public MerchantRecipeMessage[] Recipes { get; set; }`

Gets or sets crafting recipes/commissions offered by this merchant.

#### `public MerchantSellableItemMessage[] SellableItems { get; set; }`

Gets or sets player items that can be sold.

#### `public MerchantServiceMessage[] Services { get; set; }`

Gets or sets services offered by the merchant.

#### `public MerchantStockItemMessage[] Stock { get; set; }`

Gets or sets items stocked by the merchant.

## `MerchantRecipeMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One crafting recipe or special order offered by a merchant.

### Constructors

#### `public MerchantRecipeMessage()`

### Properties

#### `public int CommissionFeeCopper { get; set; }`

Gets or sets commission fee in copper pieces.

#### `public double CraftingHours { get; set; }`

Gets or sets crafting time in hours.

#### `public string Description { get; set; }`

Gets or sets commission description.

#### `public string Name { get; set; }`

Gets or sets recipe name.

#### `public string OutputItemId { get; set; }`

Gets or sets output item id.

#### `public string OutputName { get; set; }`

Gets or sets output item display name.

#### `public int OutputQuantity { get; set; }`

Gets or sets output quantity.

#### `public int RawMaterialCostCopper { get; set; }`

Gets or sets raw material cost in copper pieces.

#### `public string RecipeId { get; set; }`

Gets or sets recipe id.

#### `public string[] RequiredTools { get; set; }`

Gets or sets required tool item display names.

#### `public int TotalCostCopper { get; set; }`

Gets or sets total commission cost in copper pieces.

## `MerchantSellableItemMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One player item eligible to sell to a merchant.

### Constructors

#### `public MerchantSellableItemMessage()`

### Properties

#### `public int Charges { get; set; }`

Gets or sets current charges on the entry.

#### `public GameItemDetailMessage? Detail { get; set; }`

Gets or sets server-derived item detail for inspection and comparison.

#### `public string EntryId { get; set; }`

Gets or sets inventory entry id to sell.

#### `public bool IsAttuned { get; set; }`

Gets or sets whether the entry is currently attuned.

#### `public bool IsEquipped { get; set; }`

Gets or sets whether the entry is currently equipped.

#### `public string ItemId { get; set; }`

Gets or sets item id.

#### `public string Name { get; set; }`

Gets or sets item name.

#### `public int Quantity { get; set; }`

Gets or sets quantity owned by player.

#### `public int SellPriceCopper { get; set; }`

Gets or sets sell price in copper pieces per unit.

#### `public string? UnsellableReason { get; set; }`

Gets or sets why the entry cannot be sold, or null when sellable.

## `MerchantServiceMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One service offered by a merchant (lodging, spellcasting, healing, etc.).

### Constructors

#### `public MerchantServiceMessage()`

### Properties

#### `public int CostCopper { get; set; }`

Gets or sets cost in copper pieces.

#### `public string Description { get; set; }`

Gets or sets service description.

#### `public string Name { get; set; }`

Gets or sets service name.

#### `public string ServiceId { get; set; }`

Gets or sets service id.

## `MerchantStockItemMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One item available for purchase from a merchant.

### Constructors

#### `public MerchantStockItemMessage()`

### Properties

#### `public GameItemDetailMessage? Detail { get; set; }`

Gets or sets server-derived item detail for inspection and comparison.

#### `public string ItemId { get; set; }`

Gets or sets item id.

#### `public string Name { get; set; }`

Gets or sets item name.

#### `public int PriceCopper { get; set; }`

Gets or sets buy price in copper pieces.

#### `public int Quantity { get; set; }`

Gets or sets available quantity.

## `MerchantTradeRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to buy an item, sell an item, or purchase a service from a merchant.

### Constructors

#### `public MerchantTradeRequest()`

### Properties

#### `public string Action { get; set; }`

Gets or sets action: "buy" (item id target), "sell" (inventory entry id target), "buyback" (buyback ledger entry id target), or "service" (service id target).

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string MerchantId { get; set; }`

Gets or sets merchant id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int Quantity { get; set; }`

Gets or sets quantity; must be positive and within available limits.

#### `public string TargetId { get; set; }`

Gets or sets item id, inventory entry id, buyback entry id, or service id based on `Action`.

## `MessageFraming`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public static class`

Length-prefixed TCP framing helpers (4-byte big-endian length + payload).

### Methods

#### `public static byte[] EncodeFrame(ReadOnlySpan<byte> payload)`

Frames a payload with a 4-byte big-endian length prefix.

**Parameters:**

- `payload` (`ReadOnlySpan<byte>`): Message payload bytes.

**Returns:** Framed bytes.

#### `public static Task<byte[]?> ReadFrameAsync(Stream stream, int maxFrameBytes, CancellationToken cancellationToken)`

Reads one length-prefixed frame from a stream; returns null at clean EOF.

**Parameters:**

- `stream` (`Stream`): Stream to read.
- `maxFrameBytes` (`int`): Maximum payload size.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Payload bytes, or null at EOF.

#### `public static bool TryDecodeFrame(ReadOnlySpan<byte> buffer, int maxFrameBytes, out byte[] payload, out int consumed)`

Attempts to decode one complete frame from a buffer.

**Parameters:**

- `buffer` (`ReadOnlySpan<byte>`): Buffered bytes.
- `maxFrameBytes` (`int`): Maximum payload size.
- `payload` (`byte[]`): Decoded payload when available.
- `consumed` (`int`): Number of bytes consumed from buffer.

**Returns:** True when a complete frame was decoded.

#### `public static Task WriteFrameAsync(Stream stream, byte[] payload, CancellationToken cancellationToken)`

Writes one length-prefixed frame to a stream.

**Parameters:**

- `stream` (`Stream`): Target stream.
- `payload` (`byte[]`): Payload bytes.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** A task representing the write.

### Fields

#### `public const int DefaultMaxFrameBytes = 71303168`

Default maximum accepted frame size (68 MiB, allowing 64 MiB content-pack/export payloads plus envelope overhead).

## `OrphanedSavesResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response describing legacy/orphaned save files present in the saves directory.

### Constructors

#### `public OrphanedSavesResponse()`

### Properties

#### `public string[] Files { get; set; }`

Gets or sets orphaned save file names.

#### `public string SavesDirectory { get; set; }`

Gets or sets the saves directory path.

#### `public long TotalBytes { get; set; }`

Gets or sets total size of orphaned save files in bytes.

## `OverlandAbandonTravelRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to clear interrupted pending overland travel without refunding time or moving the party.

### Constructors

#### `public OverlandAbandonTravelRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `OverlandActionResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Unified response envelope for overland actions.

### Constructors

#### `public OverlandActionResponse()`

### Properties

#### `public string Action { get; set; }`

Gets or sets action name that was executed.

#### `public bool Arrived { get; set; }`

Gets or sets whether the party arrived at the requested destination.

#### `public string? Code { get; set; }`

Gets or sets structured error code.

#### `public string[] DiscoveredSiteIds { get; set; }`

Gets or sets newly discovered site ids.

#### `public double DistanceMiles { get; set; }`

Gets or sets distance traveled in miles.

#### `public long ElapsedSeconds { get; set; }`

Gets or sets elapsed game-clock seconds.

#### `public OverlandEncounterGroupMessage[] EncounterGroups { get; set; }`

Gets or sets rolled encounter groups.

#### `public string? EncounterTableId { get; set; }`

Gets or sets encounter table id used.

#### `public bool EncounterTriggered { get; set; }`

Gets or sets whether travel was interrupted by an encounter.

#### `public string? EnteredSceneId { get; set; }`

Gets or sets scene id entered by this action, when applicable.

#### `public OverlandEventMessage[] Events { get; set; }`

Gets or sets ordered overland events.

#### `public string Message { get; set; }`

Gets or sets human-readable status/error message.

#### `public OverlandMapSnapshotMessage? Overland { get; set; }`

Gets or sets updated fog-of-war-filtered overland snapshot.

#### `public OverlandCoordinateMessage[] PathTaken { get; set; }`

Gets or sets ordered coordinates traversed.

#### `public PendingTravelMessage? PendingTravel { get; set; }`

Gets or sets pending interrupted travel summary, if any.

#### `public GameSnapshotResponse? Snapshot { get; set; }`

Gets or sets refreshed game snapshot.

#### `public bool Success { get; set; }`

Gets or sets whether the action succeeded.

## `OverlandContinueTravelRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request exiting an encounter clearing and resuming pending travel.

### Constructors

#### `public OverlandContinueTravelRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `OverlandCoordinateMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

2D overland tile coordinate.

### Constructors

#### `public OverlandCoordinateMessage()`

### Properties

#### `public int X { get; set; }`

Gets or sets tile X.

#### `public int Y { get; set; }`

Gets or sets tile Y.

## `OverlandDropInRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request dropping into a generated wilderness clearing on the current overland tile.

### Constructors

#### `public OverlandDropInRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int? X { get; set; }`

Gets or sets optional tile X (must match current tile when provided).

#### `public int? Y { get; set; }`

Gets or sets optional tile Y (must match current tile when provided).

## `OverlandEncounterGroupMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One rolled encounter group exposed to clients.

### Constructors

#### `public OverlandEncounterGroupMessage()`

### Properties

#### `public int Count { get; set; }`

Gets or sets creature count.

#### `public string MonsterId { get; set; }`

Gets or sets monster content id.

#### `public string Name { get; set; }`

Gets or sets monster display name.

#### `public int Weight { get; set; }`

Gets or sets source table weight.

## `OverlandEnterSiteRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request entering a discovered overland site's local scene.

### Constructors

#### `public OverlandEnterSiteRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string SiteId { get; set; }`

Gets or sets site id to enter.

## `OverlandEventMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One overland exploration/travel event.

### Constructors

#### `public OverlandEventMessage()`

### Properties

#### `public string Kind { get; set; }`

Gets or sets event kind.

#### `public string? Message { get; set; }`

Gets or sets optional message.

#### `public string? SubjectId { get; set; }`

Gets or sets optional subject id.

## `OverlandExploreRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request free directional exploration one overland tile.

### Constructors

#### `public OverlandExploreRequest()`

### Properties

#### `public int Dx { get; set; }`

Gets or sets X delta (-1, 0, or 1).

#### `public int Dy { get; set; }`

Gets or sets Y delta (-1, 0, or 1).

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public OverlandTravelPace TravelPace { get; set; }`

Gets or sets travel pace.

## `OverlandLeaveToOverlandRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request leaving the current local scene back to the overland map.

### Constructors

#### `public OverlandLeaveToOverlandRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `OverlandMapResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response carrying the overland map snapshot.

### Constructors

#### `public OverlandMapResponse()`

### Properties

#### `public OverlandMapSnapshotMessage Overland { get; set; }`

Gets or sets overland snapshot.

## `OverlandMapSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Sparse fog-of-war-filtered overland map snapshot.

### Constructors

#### `public OverlandMapSnapshotMessage()`

### Properties

#### `public int Height { get; set; }`

Gets or sets map height in tiles.

#### `public OverlandCoordinateMessage PartyPosition { get; set; }`

Gets or sets current party overland position.

#### `public PendingTravelMessage? PendingTravel { get; set; }`

Gets or sets pending interrupted travel continuation, if any.

#### `public string? PresetId { get; set; }`

Gets or sets optional worldgen preset id.

#### `public OverlandRouteMessage[] Routes { get; set; }`

Gets or sets known routes between discovered sites.

#### `public OverlandSiteMessage[] Sites { get; set; }`

Gets or sets discovered sites/POIs.

#### `public string ThemeId { get; set; }`

Gets or sets active worldgen theme id.

#### `public double TileMiles { get; set; }`

Gets or sets miles per overland tile.

#### `public OverlandTileMessage[] Tiles { get; set; }`

Gets or sets revealed and visited tiles.

#### `public int Width { get; set; }`

Gets or sets map width in tiles.

#### `public string WorldName { get; set; }`

Gets or sets generated world display name.

## `OverlandPacePreviewMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Pace-specific metrics in an overland travel preview.

### Constructors

#### `public OverlandPacePreviewMessage()`

### Properties

#### `public long ArrivalClockSeconds { get; set; }`

Gets or sets expected arrival game-clock seconds.

#### `public string DifficultyLabel { get; set; }`

Gets or sets expected encounter difficulty range label.

#### `public string EffectsSummary { get; set; }`

Gets or sets travel pace check effects summary.

#### `public long ElapsedSeconds { get; set; }`

Gets or sets expected elapsed seconds.

#### `public double EncounterRiskChance { get; set; }`

Gets or sets route encounter risk chance in [0,1].

#### `public string EncounterRiskLabel { get; set; }`

Gets or sets qualitative encounter risk label.

#### `public double HazardRiskChance { get; set; }`

Gets or sets route hazard risk chance in [0,1].

#### `public string HazardRiskLabel { get; set; }`

Gets or sets qualitative hazard risk label.

#### `public OverlandTravelPace Pace { get; set; }`

Gets or sets travel pace.

## `OverlandRouteMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One known overland route connecting discovered sites.

### Constructors

#### `public OverlandRouteMessage()`

### Properties

#### `public double DistanceMiles { get; set; }`

Gets or sets route distance in miles.

#### `public string FromSiteId { get; set; }`

Gets or sets source site id.

#### `public OverlandCoordinateMessage[] Path { get; set; }`

Gets or sets ordered route coordinates.

#### `public string RoadKind { get; set; }`

Gets or sets road kind ("Trail", "Road", "Highway").

#### `public string ToSiteId { get; set; }`

Gets or sets destination site id.

## `OverlandSiteMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One discovered overland site/POI.

### Constructors

#### `public OverlandSiteMessage()`

### Properties

#### `public string[] ActiveQuestIds { get; set; }`

Gets or sets active quest ids whose current target is this site.

#### `public string BiomeId { get; set; }`

Gets or sets biome id.

#### `public int DangerTier { get; set; }`

Gets or sets regional danger tier.

#### `public bool IsCleared { get; set; }`

Gets or sets whether the party has cleared this site's hostiles.

#### `public bool IsSettlement { get; set; }`

Gets or sets whether this is a settlement or camp.

#### `public bool IsStartingSite { get; set; }`

Gets or sets whether this is the starting settlement.

#### `public bool IsTrackedQuestTarget { get; set; }`

Gets or sets whether this site is the tracked quest's target.

#### `public bool IsVisited { get; set; }`

Gets or sets whether the party has entered this site.

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public int SettlementTier { get; set; }`

Gets or sets settlement tier (0 = adventure site).

#### `public string SiteId { get; set; }`

Gets or sets stable site id.

#### `public string SiteKind { get; set; }`

Gets or sets site kind ("Settlement", "Camp", "Dungeon", "Ruin", "Cave", "Shrine", "Landmark", "Custom").

#### `public string TemplateId { get; set; }`

Gets or sets site template id.

#### `public string ThemeId { get; set; }`

Gets or sets worldgen theme id.

#### `public int X { get; set; }`

Gets or sets overland tile X.

#### `public int Y { get; set; }`

Gets or sets overland tile Y.

## `OverlandTileMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One revealed or visited overland tile.

### Constructors

#### `public OverlandTileMessage()`

### Properties

#### `public string BiomeId { get; set; }`

Gets or sets biome id.

#### `public string BiomeName { get; set; }`

Gets or sets biome display name.

#### `public int DangerTier { get; set; }`

Gets or sets regional danger tier.

#### `public double Elevation { get; set; }`

Gets or sets normalized elevation in [0.0, 1.0].

#### `public bool HasBridge { get; set; }`

Gets or sets whether a bridge spans water/river on this tile.

#### `public bool HasRiver { get; set; }`

Gets or sets whether a river runs through the tile.

#### `public bool IsPassable { get; set; }`

Gets or sets whether the tile is passable on foot.

#### `public bool IsWater { get; set; }`

Gets or sets whether the tile is deep water/ocean.

#### `public string RoadKind { get; set; }`

Gets or sets road tier ("None", "Trail", "Road", "Highway").

#### `public string ThemeId { get; set; }`

Gets or sets worldgen theme id.

#### `public string Visibility { get; set; }`

Gets or sets visibility ("Revealed" or "Visited").

#### `public int X { get; set; }`

Gets or sets tile X.

#### `public int Y { get; set; }`

Gets or sets tile Y.

## `OverlandTravelPace`

- **Assembly:** `Engine.Protocol`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Overland travel pace.

### Values

#### `Fast = 0`

Fast pace.

#### `Normal = 1`

Normal pace.

#### `Slow = 2`

Slow pace.

## `OverlandTravelPreviewRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Read-only request for a route/time/risk preview before committing overland travel.

### Constructors

#### `public OverlandTravelPreviewRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string? TargetSiteId { get; set; }`

Gets or sets optional destination site id.

#### `public int? TargetX { get; set; }`

Gets or sets optional destination tile X.

#### `public int? TargetY { get; set; }`

Gets or sets optional destination tile Y.

#### `public OverlandTravelPace TravelPace { get; set; }`

Gets or sets selected travel pace.

## `OverlandTravelPreviewResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response carrying a read-only overland travel preview.

### Constructors

#### `public OverlandTravelPreviewResponse()`

### Properties

#### `public int BridgeCrossings { get; set; }`

Gets or sets bridge tiles crossed.

#### `public string? Code { get; set; }`

Gets or sets structured error code.

#### `public double DistanceMiles { get; set; }`

Gets or sets total terrain-step distance in miles.

#### `public double HighwayMiles { get; set; }`

Gets or sets highway distance in miles.

#### `public int MaxEncounterInterruptions { get; set; }`

Gets or sets the maximum number of encounter interruptions on one travel leg.

#### `public string Message { get; set; }`

Gets or sets human-readable status/error message.

#### `public double OffRoadMiles { get; set; }`

Gets or sets off-road distance in miles.

#### `public OverlandPacePreviewMessage[] Paces { get; set; }`

Gets or sets per-pace preview options (Fast, Normal, Slow).

#### `public int RiverCrossings { get; set; }`

Gets or sets unbridged river tiles crossed.

#### `public double RoadMiles { get; set; }`

Gets or sets road distance in miles.

#### `public OverlandCoordinateMessage[] RoutePath { get; set; }`

Gets or sets the ordered route path restricted to already revealed/visited tiles and known endpoints (never contains unexplored map coordinates).

#### `public string RouteSummary { get; set; }`

Gets or sets human-readable route composition summary.

#### `public OverlandTravelPace SelectedPace { get; set; }`

Gets or sets currently selected travel pace.

#### `public bool Success { get; set; }`

Gets or sets whether the preview succeeded.

#### `public string TargetLabel { get; set; }`

Gets or sets destination display label.

#### `public double TrailMiles { get; set; }`

Gets or sets trail distance in miles.

## `OverlandTravelRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request one-action direct overland travel to a known site or tile.

### Constructors

#### `public OverlandTravelRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string? TargetSiteId { get; set; }`

Gets or sets optional destination site id.

#### `public int? TargetX { get; set; }`

Gets or sets optional destination tile X.

#### `public int? TargetY { get; set; }`

Gets or sets optional destination tile Y.

#### `public OverlandTravelPace TravelPace { get; set; }`

Gets or sets travel pace.

## `PartyUpdatedMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server broadcast emitted after a created character is placed in the party.

### Constructors

#### `public PartyUpdatedMessage()`

### Properties

#### `public Guid[] ActiveCharacterIds { get; set; }`

Gets or sets active party character ids in order.

#### `public Guid[] RosterCharacterIds { get; set; }`

Gets or sets roster character ids.

#### `public Guid UpdatedCharacterId { get; set; }`

Gets or sets the character id added/updated by this event.

## `PendingFriendRequestMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Incoming pending friend request summary.

### Constructors

#### `public PendingFriendRequestMessage()`

### Properties

#### `public long CreatedAtTicks { get; set; }`

Gets or sets creation UTC ticks.

#### `public string DisplayName { get; set; }`

Gets or sets requester display name.

#### `public string FriendTag { get; set; }`

Gets or sets requester friend tag.

#### `public Guid FromPlayerId { get; set; }`

Gets or sets requester player id.

## `PendingFriendRequestsResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response listing incoming pending friend requests.

### Constructors

#### `public PendingFriendRequestsResponse()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public PendingFriendRequestMessage[] Requests { get; set; }`

Gets or sets incoming pending requests.

## `PendingTravelMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Pending interrupted travel continuation summary.

### Constructors

#### `public PendingTravelMessage()`

### Properties

#### `public string? DestinationLabel { get; set; }`

Gets or sets destination label for display.

#### `public string? EncounterSceneId { get; set; }`

Gets or sets encounter clearing scene id when combat interrupted travel.

#### `public string? TargetSiteId { get; set; }`

Gets or sets destination site id when traveling to a site.

#### `public int? TargetX { get; set; }`

Gets or sets destination tile X when traveling to coordinates.

#### `public int? TargetY { get; set; }`

Gets or sets destination tile Y when traveling to coordinates.

#### `public OverlandTravelPace TravelPace { get; set; }`

Gets or sets travel pace used for the interrupted trip.

## `PickpocketActionResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Result of a pickpocket attempt.

### Constructors

#### `public PickpocketActionResponse()`

### Properties

#### `public int? CheckTotal { get; set; }`

Gets or sets Sleight of Hand check total.

#### `public int? Dc { get; set; }`

Gets or sets check DC.

#### `public bool Detected { get; set; }`

Gets or sets whether the target noticed the attempt.

#### `public string Message { get; set; }`

Gets or sets player-facing result message.

#### `public GameSnapshotResponse? Snapshot { get; set; }`

Gets or sets updated game snapshot.

#### `public bool Success { get; set; }`

Gets or sets whether the check succeeded.

#### `public string TargetId { get; set; }`

Gets or sets target id.

#### `public int TransferredCurrencyCopper { get; set; }`

Gets or sets transferred copper pieces.

#### `public string? TransferredItemId { get; set; }`

Gets or sets transferred item id, if any.

#### `public int TransferredQuantity { get; set; }`

Gets or sets transferred item quantity.

## `PickpocketItemMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One stealable item projected for pickpocket selection.

### Constructors

#### `public PickpocketItemMessage()`

### Properties

#### `public string ItemId { get; set; }`

Gets or sets item content id.

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public int Quantity { get; set; }`

Gets or sets available quantity.

## `PickpocketOptionsResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response listing nearby pickpocket targets.

### Constructors

#### `public PickpocketOptionsResponse()`

### Properties

#### `public PickpocketTargetMessage[] Targets { get; set; }`

Gets or sets nearby targets.

## `PickpocketTargetMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Nearby pickpocket target projection.

### Constructors

#### `public PickpocketTargetMessage()`

### Properties

#### `public int Copper { get; set; }`

Gets or sets stealable currency in copper pieces.

#### `public int Dc { get; set; }`

Gets or sets Sleight of Hand DC.

#### `public PickpocketItemMessage[] Items { get; set; }`

Gets or sets stealable items.

#### `public string? JurisdictionId { get; set; }`

Gets or sets optional jurisdiction id.

#### `public string Kind { get; set; }`

Gets or sets target kind ("npc" or "merchant").

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public string TargetId { get; set; }`

Gets or sets stable target id.

#### `public int X { get; set; }`

Gets or sets grid x coordinate.

#### `public int Y { get; set; }`

Gets or sets grid y coordinate.

#### `public int Z { get; set; }`

Gets or sets vertical layer Z.

## `PickupLootRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request picking up an unclaimed loot drop in the current scene.

### Constructors

#### `public PickupLootRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid LootId { get; set; }`

Gets or sets loot drop id to pick up.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `PingRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Lightweight connection latency probe request.

### Constructors

#### `public PingRequest()`

### Properties

#### `public long ClientUtcTicks { get; set; }`

Gets or sets client UTC ticks at send time.

#### `public Guid GameId { get; set; }`

Gets or sets optional game id when probing during a session.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `PingResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Connection latency probe response.

### Constructors

#### `public PingResponse()`

### Properties

#### `public long ClientUtcTicks { get; set; }`

Gets or sets echoed client UTC ticks.

#### `public Guid PlayerId { get; set; }`

Gets or sets echoing player id.

#### `public long ServerUtcTicks { get; set; }`

Gets or sets server UTC ticks at response time.

## `PrepareSpellsRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request replacing prepared spells using a post-Long-Rest preparation window.

### Constructors

#### `public PrepareSpellsRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string[] PreparedSpellIds { get; set; }`

Gets or sets new prepared spell ids.

## `PresenceUpdatedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Friend presence update event.

### Constructors

#### `public PresenceUpdatedEvent()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public int Status { get; set; }`

Gets or sets presence int value.

#### `public long UpdatedAtTicks { get; set; }`

Gets or sets update UTC ticks.

## `PreviewCreationRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request a non-mutating preview of the current draft or a candidate creation choice.

### Constructors

#### `public PreviewCreationRequest()`

### Properties

#### `public CreationChoiceRequest? Choice { get; set; }`

Gets or sets optional candidate choice to preview without committing.

#### `public Guid PlayerId { get; set; }`

Gets or sets creating player id.

## `PreviewCreationResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response carrying a server-calculated creation preview.

### Constructors

#### `public PreviewCreationResponse()`

### Properties

#### `public string? Code { get; set; }`

Gets or sets error code.

#### `public string? Message { get; set; }`

Gets or sets error message.

#### `public CreationPreviewMessage? Preview { get; set; }`

Gets or sets preview.

#### `public bool Success { get; set; }`

Gets or sets whether preview generation succeeded.

## `PreviewLevelUpRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request a non-mutating preview of a level-up draft selection.

### Constructors

#### `public PreviewLevelUpRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public LevelUpSelectionMessage Selection { get; set; }`

Gets or sets draft selection.

## `PreviewProceduralWorldRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request generating a read-only procedural world preview with candidate starting locations.

### Constructors

#### `public PreviewProceduralWorldRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public WorldCreationSettingsMessage WorldCreation { get; set; }`

Gets or sets world creation settings to preview.

## `PreviewProceduralWorldResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response describing a generated procedural world preview and ranked starting-location candidates.

### Constructors

#### `public PreviewProceduralWorldResponse()`

### Properties

#### `public StartingSiteOptionMessage[] Candidates { get; set; }`

Gets or sets ranked generated settlement candidates (eligible first, easiest to hardest).

#### `public string? ErrorCode { get; set; }`

Gets or sets structured error code when preview failed.

#### `public int Height { get; set; }`

Gets or sets generated map height in tiles.

#### `public string Message { get; set; }`

Gets or sets result message.

#### `public string? PresetId { get; set; }`

Gets or sets the effective worldgen preset id, if any.

#### `public bool Success { get; set; }`

Gets or sets whether preview generation succeeded.

#### `public string ThemeId { get; set; }`

Gets or sets the effective worldgen theme id.

#### `public int Width { get; set; }`

Gets or sets generated map width in tiles.

#### `public string WorldName { get; set; }`

Gets or sets the generated world name.

#### `public ulong WorldSeed { get; set; }`

Gets or sets the deterministic world seed used for this preview (rolled if no seed was supplied).

## `ProfileAuthenticatedResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Profile authenticated response.

### Constructors

#### `public ProfileAuthenticatedResponse()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public string FriendTag { get; set; }`

Gets or sets friend tag.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public string Username { get; set; }`

Gets or sets username.

## `ProfileSearchResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response listing matching profiles for friend request pickers.

### Constructors

#### `public ProfileSearchResponse()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public ProfileSearchResultMessage[] Results { get; set; }`

Gets or sets matching profiles.

## `ProfileSearchResultMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Profile summary result for player-search pickers.

### Constructors

#### `public ProfileSearchResultMessage()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public string FriendTag { get; set; }`

Gets or sets friend tag.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `ProtocolAppVersion`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public static class`

Diagnostic application/build version helper (never used for protocol compatibility).

### Methods

#### `public static string Get(Assembly assembly)`

Reads a bounded diagnostic version string from an assembly's informational version (falling back to assembly version).

**Parameters:**

- `assembly` (`Assembly`): Assembly to inspect.

**Returns:** Diagnostic version text.

## `ProtocolEnumContract`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Canonical wire-enum contract for an enum that is not declared in Engine.Protocol but is carried in protocol int fields.

### Constructors

#### `public ProtocolEnumContract(string name, IEnumerable<ProtocolEnumValue> values)`

Initializes a new instance of the `ProtocolEnumContract` class.

**Parameters:**

- `name` (`string`): Contract/enum name used in the protocol guide and schema manifest.
- `values` (`IEnumerable<ProtocolEnumValue>`): Member names and integer wire values.

### Properties

#### `public string Name { get; }`

Gets contract/enum name.

#### `public IReadOnlyList<ProtocolEnumValue> Values { get; }`

Gets member names and integer wire values.

## `ProtocolEnumValue`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ProtocolEnumValue>`

One named value in an external wire-enum contract carried in protocol int fields.

### Constructors

#### `public ProtocolEnumValue(string Name, long Value)`

One named value in an external wire-enum contract carried in protocol int fields.

**Parameters:**

- `Name` (`string`): Enum member name.
- `Value` (`long`): Wire integer value.

### Properties

#### `public string Name { get; init; }`

Enum member name.

#### `public long Value { get; init; }`

Wire integer value.

## `ProtocolHandshakeException`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`
- **Base type:** `Exception`
- **Implements:** `ISerializable`

Typed client-side handshake rejection/failure with structured server rejection data.

### Constructors

#### `public ProtocolHandshakeException(string code, string message, string? serverVersion, HandshakeRejected? rejection, Exception? innerException)`

Initializes a new instance of the `ProtocolHandshakeException` class.

**Parameters:**

- `code` (`string`): Machine-readable handshake failure/rejection code.
- `message` (`string`): Human-readable actionable error message.
- `serverVersion` (`string?`): Optional server application version.
- `rejection` (`HandshakeRejected?`): Optional structured rejection returned by the server.
- `innerException` (`Exception?`): Optional underlying exception.

### Properties

#### `public string Code { get; }`

Gets the machine-readable failure/rejection code.

#### `public int? ExpectedProtocolRevision { get; }`

Gets the server's expected protocol revision when available.

#### `public string? ExpectedSchemaFingerprint { get; }`

Gets the server's expected schema fingerprint when available.

#### `public int? ReceivedProtocolRevision { get; }`

Gets the received client protocol revision when available.

#### `public string? ReceivedSchemaFingerprint { get; }`

Gets the received client schema fingerprint when available.

#### `public HandshakeRejected? Rejection { get; }`

Gets the structured server rejection when the server returned one.

#### `public string? ServerVersion { get; }`

Gets the diagnostic server version when available.

## `ProtocolPacketCodec`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public static class`

Reflection-based registry for typed MessagePack protocol DTO packing/unpacking.

### Properties

#### `public static IReadOnlyCollection<string> RegisteredTypeNames { get; }`

Gets all registered protocol DTO type names.

### Methods

#### `public static byte[] Pack(object message, Guid requestId)`

Serializes a typed message into an unframed wire envelope.

**Parameters:**

- `message` (`object`): Protocol DTO.
- `requestId` (`Guid`): Correlation id.

**Returns:** Wire envelope bytes.

#### `public static ValueTuple<Guid, string, object> Unpack(byte[] wireBytes)`

Unpacks an unframed wire envelope into a typed protocol DTO.

**Parameters:**

- `wireBytes` (`byte[]`): Wire envelope bytes.

**Returns:** Correlation id, DTO type name, and deserialized DTO.

## `ProtocolSchema`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public static class`

Deterministic protocol-contract schema metadata. The schema fingerprint covers every protocol DTO key/type layout, Engine.Protocol enum wire values, and canonical wire-enum contracts for enum-like int fields.

### Properties

#### `public static string Fingerprint { get; }`

Gets the deterministic lowercase-hex SHA-256 schema fingerprint for the current Engine.Protocol assembly.

#### `public static string Manifest { get; }`

Gets the canonical manifest for the current Engine.Protocol assembly.

#### `public static IReadOnlyList<ProtocolEnumContract> WireEnumContracts { get; }`

Gets the canonical external wire-enum contracts carried in protocol int fields.

### Methods

#### `public static string BuildManifest(IEnumerable<Type> dtoTypes, IEnumerable<Type> enumTypes, IEnumerable<ProtocolEnumContract>? wireEnumContracts)`

Builds a canonical schema manifest for explicit protocol types and wire-enum contracts.

**Parameters:**

- `dtoTypes` (`IEnumerable<Type>`): MessagePack DTO types to include.
- `enumTypes` (`IEnumerable<Type>`): Protocol-declared enum types to include.
- `wireEnumContracts` (`IEnumerable<ProtocolEnumContract>?`): External wire-enum contracts; null uses the built-in contracts.

**Returns:** Canonical manifest text with LF line endings.

#### `public static string ComputeFingerprint(IEnumerable<Type> dtoTypes, IEnumerable<Type> enumTypes, IEnumerable<ProtocolEnumContract>? wireEnumContracts)`

Computes a deterministic lowercase-hex SHA-256 schema fingerprint for explicit protocol types and wire-enum contracts.

**Parameters:**

- `dtoTypes` (`IEnumerable<Type>`): MessagePack DTO types to include.
- `enumTypes` (`IEnumerable<Type>`): Protocol-declared enum types to include.
- `wireEnumContracts` (`IEnumerable<ProtocolEnumContract>?`): External wire-enum contracts; null uses the built-in contracts.

**Returns:** Lowercase-hex SHA-256 digest.

#### `public static string HashManifest(string manifest)`

Computes the lowercase-hex SHA-256 fingerprint of a canonical manifest.

**Parameters:**

- `manifest` (`string`): Canonical manifest text.

**Returns:** Lowercase-hex SHA-256 digest.

### Fields

#### `public const string ManifestFormat = "3drpg.protocol-schema/1"`

Schema manifest format identifier.

## `ProtocolVersion`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public static class`

Protocol contract version shared by clients and servers.

### Properties

#### `public static string SchemaFingerprint { get; }`

Current deterministic lowercase-hex schema fingerprint.

### Fields

#### `public const int Revision = 8`

Current monotonic protocol revision. Bump on any wire-visible contract change.

## `PublicLobbyListResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response listing public lobbies sorted by name.

### Constructors

#### `public PublicLobbyListResponse()`

### Properties

#### `public PublicLobbySummaryMessage[] Lobbies { get; set; }`

Gets or sets public lobby summaries.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `PublicLobbySummaryMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Summary of one public lobby for the browser.

### Constructors

#### `public PublicLobbySummaryMessage()`

### Properties

#### `public string JoinCode { get; set; }`

Gets or sets join code.

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public int MaxPlayers { get; set; }`

Gets or sets maximum players.

#### `public int MaxSpectators { get; set; }`

Gets or sets maximum spectators.

#### `public string Name { get; set; }`

Gets or sets lobby name.

#### `public int PlayerCount { get; set; }`

Gets or sets current player count.

#### `public int SpectatorCount { get; set; }`

Gets or sets current spectator count.

#### `public int Status { get; set; }`

Gets or sets LobbyStatus int value.

#### `public int Visibility { get; set; }`

Gets or sets LobbyVisibility int value.

## `QuestJournalEntryMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One quest entry in the quest journal.

### Constructors

#### `public QuestJournalEntryMessage()`

### Properties

#### `public long? CooldownRemainingSeconds { get; set; }`

Gets or sets remaining seconds until a repeatable terminal quest may be offered again.

#### `public long? CooldownUntilSeconds { get; set; }`

Gets or sets the game-clock second when a repeatable terminal quest's re-offer cooldown ends.

#### `public string Description { get; set; }`

Gets or sets quest description.

#### `public long? ExpiresAtSeconds { get; set; }`

Gets or sets the game-clock second when an active timed quest expires.

#### `public bool IsTracked { get; set; }`

Gets or sets whether this quest is the party's tracked quest.

#### `public QuestLocationMessage? Location { get; set; }`

Gets or sets the primary spatial guidance location for the current stage/objective.

#### `public string Name { get; set; }`

Gets or sets quest title.

#### `public QuestObjectiveMessage[] Objectives { get; set; }`

Gets or sets objectives for the current stage.

#### `public string QuestId { get; set; }`

Gets or sets quest id.

#### `public long? RemainingSeconds { get; set; }`

Gets or sets remaining seconds before an active timed quest expires.

#### `public string StageDescription { get; set; }`

Gets or sets current stage description.

#### `public string StageName { get; set; }`

Gets or sets current stage name.

#### `public string Status { get; set; }`

Gets or sets status (Active, ReadyToTurnIn, Completed, Failed, Expired, Reassigned).

## `QuestJournalResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response listing active and completed quests.

### Constructors

#### `public QuestJournalResponse()`

### Properties

#### `public QuestJournalEntryMessage[] Quests { get; set; }`

Gets or sets quest entries.

#### `public GameSnapshotResponse? Snapshot { get; set; }`

Gets or sets refreshed game snapshot when available.

#### `public string? TrackedQuestId { get; set; }`

Gets or sets the party-shared tracked quest id, if any.

## `QuestLocationMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Resolved spatial guidance metadata for a quest or objective.

### Constructors

#### `public QuestLocationMessage()`

### Properties

#### `public int? BearingDegrees { get; set; }`

Gets or sets compass bearing in degrees clockwise from north.

#### `public string? BearingLabel { get; set; }`

Gets or sets compass bearing label ("N", "NE", etc.) when a known overland target exists.

#### `public double? DistanceMiles { get; set; }`

Gets or sets terrain-weighted route distance in miles for known overland targets.

#### `public long? EtaFastSeconds { get; set; }`

Gets or sets route ETA seconds at Fast pace.

#### `public long? EtaNormalSeconds { get; set; }`

Gets or sets route ETA seconds at Normal pace.

#### `public long? EtaSlowSeconds { get; set; }`

Gets or sets route ETA seconds at Slow pace.

#### `public bool IsCleared { get; set; }`

Gets or sets whether the party has cleared this site.

#### `public bool IsHere { get; set; }`

Gets or sets whether the party is currently at this location.

#### `public bool IsKnown { get; set; }`

Gets or sets whether the location is known to the party.

#### `public bool IsVisited { get; set; }`

Gets or sets whether the party has visited this site.

#### `public string Kind { get; set; }`

Gets or sets location kind ("OverlandSite" or "Scene").

#### `public string Name { get; set; }`

Gets or sets display name.

#### `public string? SceneId { get; set; }`

Gets or sets optional scene id.

#### `public string? SiteId { get; set; }`

Gets or sets optional overland site id.

#### `public int? X { get; set; }`

Gets or sets overland tile X when the location is a known site.

#### `public int? Y { get; set; }`

Gets or sets overland tile Y when the location is a known site.

## `QuestObjectiveMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One quest objective entry in the journal.

### Constructors

#### `public QuestObjectiveMessage()`

### Properties

#### `public bool Completed { get; set; }`

Gets or sets whether completed.

#### `public int CurrentCount { get; set; }`

Gets or sets current progress count.

#### `public string Description { get; set; }`

Gets or sets description.

#### `public QuestLocationMessage? Location { get; set; }`

Gets or sets optional spatial location for this objective.

#### `public string ObjectiveId { get; set; }`

Gets or sets objective id.

#### `public bool Optional { get; set; }`

Gets or sets whether optional.

#### `public int RequiredCount { get; set; }`

Gets or sets required count.

## `RecoverVaultCharacterRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request restoring a campaign character into the Vault as a new master.

### Constructors

#### `public RecoverVaultCharacterRequest()`

### Properties

#### `public Guid CampaignCharacterId { get; set; }`

Gets or sets campaign-local character id.

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public string SourceId { get; set; }`

Gets or sets source id (game id for sessions, save id for saves).

#### `public string SourceKind { get; set; }`

Gets or sets source kind (session or save).

## `RecoverableVaultCharacterMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Recoverable campaign character candidate for Vault restoration.

### Constructors

#### `public RecoverableVaultCharacterMessage()`

### Properties

#### `public Guid CampaignCharacterId { get; set; }`

Gets or sets campaign-local character id.

#### `public string? CampaignId { get; set; }`

Gets or sets campaign pack id.

#### `public string? CampaignName { get; set; }`

Gets or sets campaign name.

#### `public string ClassId { get; set; }`

Gets or sets class id.

#### `public int Level { get; set; }`

Gets or sets character level.

#### `public string Name { get; set; }`

Gets or sets character name.

#### `public int? PreviousVaultBaseVersion { get; set; }`

Gets or sets previous vault base version when present.

#### `public Guid? PreviousVaultCharacterId { get; set; }`

Gets or sets previous vault character id when present.

#### `public string SourceId { get; set; }`

Gets or sets source id (game id for sessions, save id for saves).

#### `public string SourceKind { get; set; }`

Gets or sets source kind (session or save).

#### `public string SourceLabel { get; set; }`

Gets or sets human-readable source label.

#### `public string SpeciesId { get; set; }`

Gets or sets species id.

#### `public string? WorldName { get; set; }`

Gets or sets optional world name.

## `RemoveFriendMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request removing a friend.

### Constructors

#### `public RemoveFriendMessage()`

### Properties

#### `public Guid FriendId { get; set; }`

Gets or sets friend id.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `RenameSaveRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Owner request to rename an owned save slot.

### Constructors

#### `public RenameSaveRequest()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets new display name.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string SaveId { get; set; }`

Gets or sets save slot id.

## `RespondFriendRequestMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request responding to a friend request.

### Constructors

#### `public RespondFriendRequestMessage()`

### Properties

#### `public bool Accept { get; set; }`

Gets or sets acceptance flag.

#### `public Guid FromPlayerId { get; set; }`

Gets or sets requester id.

#### `public Guid PlayerId { get; set; }`

Gets or sets responder player id.

## `RestCharacterChoiceMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Per-character personal choices applied atomically with a rest.

### Constructors

#### `public RestCharacterChoiceMessage()`

### Properties

#### `public Guid CharacterId { get; set; }`

Gets or sets character id.

#### `public Dictionary<string, string[]>? ChoiceUpdates { get; set; }`

Gets or sets optional rest-swap choice updates keyed by canonical feature or sub-choice key.

#### `public int HitDiceToSpend { get; set; }`

Gets or sets number of Hit Dice to spend during a Short Rest.

#### `public string[]? PreparedSpellIds { get; set; }`

Gets or sets optional prepared spell ids to apply with a Long Rest.

#### `public string? SwapInWeaponMasteryId { get; set; }`

Gets or sets optional new weapon item id to master on a Long Rest.

#### `public string? SwapOutWeaponMasteryId { get; set; }`

Gets or sets optional mastered weapon item id to replace on a Long Rest.

## `RunDiagnosticsResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Diagnostic summary for the TUI inspector overlay. Player-safe fields describe only already-visible run/map, current tile/region/culture, and active scene/slice metadata; master seed and undiscovered-site/spawn counts are populated only when `IsHost` is true.

### Constructors

#### `public RunDiagnosticsResponse()`

### Properties

#### `public int ActiveCeilingHeightFeet { get; set; }`

Gets or sets active layer ceiling height in feet.

#### `public int ActiveElevationFeet { get; set; }`

Gets or sets active layer floor elevation in feet.

#### `public int ActiveZ { get; set; }`

Gets or sets observing character's active elevation layer Z.

#### `public string? Code { get; set; }`

Gets or sets structured error code when failed.

#### `public string? CurrentSceneId { get; set; }`

Gets or sets current local scene id, when in a local scene.

#### `public string? CurrentSceneName { get; set; }`

Gets or sets current local scene display name, when in a local scene.

#### `public int DiscoveredSiteCount { get; set; }`

Gets or sets count of discovered sites.

#### `public int? FocusX { get; set; }`

Gets or sets observing/controlled character grid X in the active local scene.

#### `public int? FocusY { get; set; }`

Gets or sets observing/controlled character grid Y in the active local scene.

#### `public int? FocusZ { get; set; }`

Gets or sets observing/controlled character elevation layer Z in the active local scene.

#### `public string GeneratorVersion { get; set; }`

Gets or sets procedural generator semantic version.

#### `public int Height { get; set; }`

Gets or sets overland map height in tiles.

#### `public bool InCombat { get; set; }`

Gets or sets whether the session is in active combat.

#### `public bool IsHost { get; set; }`

Gets or sets whether the requester is the session host.

#### `public bool IsProceduralWorld { get; set; }`

Gets or sets whether the session has a procedural overland world.

#### `public int KnownRouteCount { get; set; }`

Gets or sets count of routes between discovered sites.

#### `public string Message { get; set; }`

Gets or sets human-readable status/error message.

#### `public OverlandCoordinateMessage? PartyPosition { get; set; }`

Gets or sets current party overland position.

#### `public string? PendingTravelEncounterSceneId { get; set; }`

Gets or sets pending interrupted-travel encounter clearing scene id, when present.

#### `public string? PendingTravelLabel { get; set; }`

Gets or sets pending interrupted-travel destination label, when present.

#### `public string? PendingTravelPace { get; set; }`

Gets or sets pending interrupted-travel pace label, when present.

#### `public string? PresetId { get; set; }`

Gets or sets optional worldgen preset id.

#### `public int? RealizedSiteCount { get; set; }`

Gets or sets realized site record count when the requester is the host; null otherwise.

#### `public string? RegionCultureId { get; set; }`

Gets or sets dominant culture id for the current region.

#### `public string? RegionCultureName { get; set; }`

Gets or sets dominant culture display name for the current region.

#### `public string? RegionKey { get; set; }`

Gets or sets current region key (for example `region-1-0`).

#### `public int RevealedTileCount { get; set; }`

Gets or sets count of revealed overland tiles.

#### `public int SceneConnectorCount { get; set; }`

Gets or sets traversable vertical connector count touching the active layer.

#### `public int SceneDetectedTrapCount { get; set; }`

Gets or sets detected trap count in the current scene.

#### `public int SceneDoorCount { get; set; }`

Gets or sets door count on the active layer.

#### `public int SceneHeight { get; set; }`

Gets or sets current local scene grid height.

#### `public int SceneLayerCount { get; set; }`

Gets or sets current local scene elevation layer count.

#### `public int SceneLightCount { get; set; }`

Gets or sets light source count on the active layer.

#### `public int SceneTrapCount { get; set; }`

Gets or sets trap count on the active layer.

#### `public int SceneWidth { get; set; }`

Gets or sets current local scene grid width.

#### `public bool Success { get; set; }`

Gets or sets whether diagnostics were produced.

#### `public string ThemeId { get; set; }`

Gets or sets active worldgen theme id.

#### `public string? TileBiomeId { get; set; }`

Gets or sets current tile biome id.

#### `public string? TileBiomeName { get; set; }`

Gets or sets current tile biome display name.

#### `public int? TileDangerTier { get; set; }`

Gets or sets current tile regional danger tier.

#### `public double? TileElevation { get; set; }`

Gets or sets current tile normalized elevation in [0.0, 1.0].

#### `public bool? TileHasBridge { get; set; }`

Gets or sets whether the current tile has a bridge.

#### `public bool? TileHasRiver { get; set; }`

Gets or sets whether the current tile has a river.

#### `public bool? TileIsWater { get; set; }`

Gets or sets whether the current tile is water.

#### `public double TileMiles { get; set; }`

Gets or sets miles per overland tile.

#### `public string? TileRoadKind { get; set; }`

Gets or sets current tile road kind.

#### `public int? TotalSiteCount { get; set; }`

Gets or sets total map site count when the requester is the host; null otherwise.

#### `public int? UndiscoveredSiteCount { get; set; }`

Gets or sets undiscovered site count when the requester is the host; null otherwise.

#### `public GameViewMode ViewMode { get; set; }`

Gets or sets top-level game view mode.

#### `public int VisitedTileCount { get; set; }`

Gets or sets count of visited overland tiles.

#### `public int Width { get; set; }`

Gets or sets overland map width in tiles.

#### `public string WorldName { get; set; }`

Gets or sets generated world display name.

#### `public ulong? WorldSeed { get; set; }`

Gets or sets the master world seed when the requester is the host; null for all other requesters.

## `SaveCompletedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server event emitted after a successful save.

### Constructors

#### `public SaveCompletedEvent()`

### Properties

#### `public bool AutoSave { get; set; }`

Gets or sets whether this was an autosave.

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public long ElapsedSeconds { get; set; }`

Gets or sets elapsed game seconds.

#### `public string SaveId { get; set; }`

Gets or sets save id.

#### `public long UpdatedAtTicks { get; set; }`

Gets or sets update UTC ticks.

## `SaveFailedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server event emitted when save/load fails.

### Constructors

#### `public SaveFailedEvent()`

### Properties

#### `public string Code { get; set; }`

Gets or sets structured error code.

#### `public string Message { get; set; }`

Gets or sets error message.

## `SaveGameRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Host request to save the current game to a slot.

### Constructors

#### `public SaveGameRequest()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public Guid GameId { get; set; }`

Gets or sets optional running game id (when empty, resolves the requesting player's active session).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string SaveId { get; set; }`

Gets or sets save slot id.

#### `public string? Tag { get; set; }`

Gets or sets optional player tag for the saved slot (null preserves an existing tag, blank clears it for a new/selected slot).

## `SaveGenerationMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Metadata for one recoverable snapshot generation within a save slot.

### Constructors

#### `public SaveGenerationMessage()`

### Properties

#### `public long CreatedAtTicks { get; set; }`

Gets or sets snapshot creation UTC ticks.

#### `public long ElapsedSeconds { get; set; }`

Gets or sets game-clock elapsed seconds captured in the snapshot.

#### `public int Index { get; set; }`

Gets or sets zero-based generation index ordered newest first.

#### `public bool IsAutosave { get; set; }`

Gets or sets whether this generation was written by an autosave.

#### `public string? SceneId { get; set; }`

Gets or sets current scene id captured in the snapshot.

## `SaveListResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Server response listing save slots.

### Constructors

#### `public SaveListResponse()`

### Properties

#### `public SaveSlotMessage[] Saves { get; set; }`

Gets or sets save slots.

## `SaveSlotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Queryable save slot metadata message.

### Constructors

#### `public SaveSlotMessage()`

### Properties

#### `public string? CampaignId { get; set; }`

Gets or sets bound campaign pack id.

#### `public string? CampaignVersion { get; set; }`

Gets or sets bound campaign version.

#### `public string ContentFingerprint { get; set; }`

Gets or sets content fingerprint.

#### `public bool Corrupt { get; set; }`

Gets or sets corrupt flag.

#### `public long CreatedAtTicks { get; set; }`

Gets or sets creation UTC ticks.

#### `public string DisplayName { get; set; }`

Gets or sets display name.

#### `public long ElapsedSeconds { get; set; }`

Gets or sets elapsed game seconds.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public SaveGenerationMessage[] Generations { get; set; }`

Gets or sets recoverable snapshot generations for this slot, newest first.

#### `public bool HasPreviousGeneration { get; set; }`

Gets or sets whether this slot has a previous snapshot generation available for recovery.

#### `public Guid? HostPlayerId { get; set; }`

Gets or sets host player id.

#### `public bool InUse { get; set; }`

Gets or sets whether this slot is currently bound to a live session.

#### `public bool LastSaveWasAutosave { get; set; }`

Gets or sets whether the last write to this slot was an autosave.

#### `public string[]? ModPackIds { get; set; }`

Gets or sets active ordered mod pack ids.

#### `public bool NeedsMigration { get; set; }`

Gets or sets needs-migration flag.

#### `public string PartySummary { get; set; }`

Gets or sets party summary.

#### `public bool Recovered { get; set; }`

Gets or sets recovered flag.

#### `public string SaveId { get; set; }`

Gets or sets save id.

#### `public string? SceneId { get; set; }`

Gets or sets current scene id.

#### `public int SchemaVersion { get; set; }`

Gets or sets schema version.

#### `public string? Tag { get; set; }`

Gets or sets optional player tag/label for the slot.

#### `public long UpdatedAtTicks { get; set; }`

Gets or sets update UTC ticks.

#### `public string? WorldName { get; set; }`

Gets or sets optional player-facing procedural world name.

#### `public ulong? WorldSeed { get; set; }`

Gets or sets procedural world seed.

#### `public string? WorldgenThemeId { get; set; }`

Gets or sets procedural worldgen theme id.

## `SaveSlotOperationResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Result of a save-slot metadata mutation (rename, tag, or duplicate).

### Constructors

#### `public SaveSlotOperationResponse()`

### Properties

#### `public string Message { get; set; }`

Gets or sets human-readable result message.

#### `public SaveSlotMessage[] Saves { get; set; }`

Gets or sets the refreshed owned save list.

#### `public SaveSlotMessage? Slot { get; set; }`

Gets or sets the affected save slot metadata.

#### `public bool Success { get; set; }`

Gets or sets whether the operation succeeded.

## `SceneDepthHintSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Drop-off depth hint for an open/void cell looking down onto a lower floor.

### Constructors

#### `public SceneDepthHintSnapshotMessage()`

### Properties

#### `public string BelowGlyph { get; set; }`

Gets or sets terrain symbol of the lower surface.

#### `public int BelowZ { get; set; }`

Gets or sets lower layer Z.

#### `public int DropFeet { get; set; }`

Gets or sets vertical drop in feet.

#### `public int X { get; set; }`

Gets or sets grid X.

#### `public int Y { get; set; }`

Gets or sets grid Y.

## `SceneExitSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Visible exit trigger in the current scene.

### Constructors

#### `public SceneExitSnapshotMessage()`

### Properties

#### `public string TargetSceneId { get; set; }`

Gets or sets destination scene id.

#### `public string TargetSceneName { get; set; }`

Gets or sets destination scene display name.

#### `public string TriggerId { get; set; }`

Gets or sets trigger id.

#### `public int X { get; set; }`

Gets or sets 3D grid X coordinate (-1 when unplaced).

#### `public int Y { get; set; }`

Gets or sets 3D grid Y coordinate (-1 when unplaced).

#### `public int Z { get; set; }`

Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).

## `SceneLayerSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One elevation layer snapshot for `Full3D` clients.

### Constructors

#### `public SceneLayerSnapshotMessage()`

### Properties

#### `public int CeilingHeightFeet { get; set; }`

Gets or sets clear ceiling height in feet.

#### `public int ElevationFeet { get; set; }`

Gets or sets canonical floor elevation in feet.

#### `public string[] TerrainRows { get; set; }`

Gets or sets 2D terrain rows for this layer.

#### `public int Z { get; set; }`

Gets or sets vertical elevation layer Z.

## `SceneMerchantSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Merchant present in the current scene.

### Constructors

#### `public SceneMerchantSnapshotMessage()`

### Properties

#### `public string MerchantId { get; set; }`

Gets or sets merchant id.

#### `public string MerchantType { get; set; }`

Gets or sets merchant type (e.g., GuildQuartermaster, Apothecary, Fence).

#### `public string Name { get; set; }`

Gets or sets merchant display name.

#### `public int X { get; set; }`

Gets or sets 3D grid X coordinate (-1 when unplaced).

#### `public int Y { get; set; }`

Gets or sets 3D grid Y coordinate (-1 when unplaced).

#### `public int Z { get; set; }`

Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).

## `SceneNpcSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

NPC present in the current scene.

### Constructors

#### `public SceneNpcSnapshotMessage()`

### Properties

#### `public string Attitude { get; set; }`

Gets or sets current attitude (Friendly, Indifferent, Hostile).

#### `public string? DialogueId { get; set; }`

Gets or sets optional default dialogue id.

#### `public string Name { get; set; }`

Gets or sets NPC display name.

#### `public string NpcId { get; set; }`

Gets or sets NPC id.

#### `public string? Title { get; set; }`

Gets or sets optional title.

#### `public int X { get; set; }`

Gets or sets 3D grid X coordinate (-1 when unplaced).

#### `public int Y { get; set; }`

Gets or sets 3D grid Y coordinate (-1 when unplaced).

#### `public int Z { get; set; }`

Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).

## `SceneProjectionMode`

- **Assembly:** `Engine.Protocol`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Server-side scene projection mode requested by a client.

### Values

#### `LayerSlice2D = 0`

Server projects the active elevation layer Z into a 2D slice with connector glyphs and drop-off depth hints.

#### `TopDown2D = 1`

Server projects the highest non-void surface across all elevation layers.

#### `Full3D = 2`

Server sends all 3D elevation layers and vertical connectors alongside the active slice.

## `SceneVerticalConnectorSnapshotMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Vertical connector snapshot linking two elevation layers.

### Constructors

#### `public SceneVerticalConnectorSnapshotMessage()`

### Properties

#### `public bool Bidirectional { get; set; }`

Gets or sets whether bidirectional.

#### `public int? ClimbDC { get; set; }`

Gets or sets optional Athletics climb DC.

#### `public string ConnectorId { get; set; }`

Gets or sets connector id.

#### `public int FromX { get; set; }`

Gets or sets source grid X.

#### `public int FromY { get; set; }`

Gets or sets source grid Y.

#### `public int FromZ { get; set; }`

Gets or sets source layer Z.

#### `public string Glyph { get; set; }`

Gets or sets canonical ASCII/2D glyph for this connector on the active slice.

#### `public string Kind { get; set; }`

Gets or sets connector kind (Stairs, Ramp, Ladder, Ledge, Pit, Chute).

#### `public int ToX { get; set; }`

Gets or sets destination grid X.

#### `public int ToY { get; set; }`

Gets or sets destination grid Y.

#### `public int ToZ { get; set; }`

Gets or sets destination layer Z.

## `SearchProfilesRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request searching player profiles by friend tag, username, or display name fragment.

### Constructors

#### `public SearchProfilesRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string Query { get; set; }`

Gets or sets search query.

## `SendFriendRequestMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request sending a friend request.

### Constructors

#### `public SendFriendRequestMessage()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets requester player id.

#### `public Guid TargetPlayerId { get; set; }`

Gets or sets target player id.

## `SetFollowTargetRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request setting spectator follow target.

### Constructors

#### `public SetFollowTargetRequest()`

### Properties

#### `public Guid? FollowCharacterId { get; set; }`

Gets or sets follow target character id.

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets actor id.

#### `public Guid TargetPlayerId { get; set; }`

Gets or sets target spectator member id.

## `SetLobbyReadyRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request changing readiness.

### Constructors

#### `public SetLobbyReadyRequest()`

### Properties

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public bool Ready { get; set; }`

Gets or sets ready state.

## `SetLobbyRoleRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request changing a member role.

### Constructors

#### `public SetLobbyRoleRequest()`

### Properties

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets actor id.

#### `public int Role { get; set; }`

Gets or sets LobbyRole int value.

#### `public Guid TargetPlayerId { get; set; }`

Gets or sets target member id.

## `SetPresenceRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request toggling manual Away presence.

### Constructors

#### `public SetPresenceRequest()`

### Properties

#### `public bool Away { get; set; }`

Gets or sets whether the player should be marked Away.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `SetTrackedQuestRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to track or untrack a party quest.

### Constructors

#### `public SetTrackedQuestRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string? QuestId { get; set; }`

Gets or sets quest id to track, or null/empty to untrack.

## `StartCharacterRepairRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Client request to audit and start repairing an incomplete Vault character.

### Constructors

#### `public StartCharacterRepairRequest()`

### Properties

#### `public Guid? GameId { get; set; }`

Gets or sets optional active campaign game id when repairing a character in a loaded session.

#### `public Guid PlayerId { get; set; }`

Gets or sets owning player id.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets Vault character id (or campaign character id when GameId is specified).

## `StartDialogueRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to initiate dialogue with an NPC in the current scene.

### Constructors

#### `public StartDialogueRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string NpcId { get; set; }`

Gets or sets NPC id (or explicit dialogue id).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `StartLobbyRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request starting a lobby/game.

### Constructors

#### `public StartLobbyRequest()`

### Properties

#### `public Guid[]? ActivePartyCharacterIds { get; set; }`

Gets or sets active party character ids.

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets host player id.

## `StartingSiteOptionMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

One generated settlement candidate from a procedural world preview.

### Constructors

#### `public StartingSiteOptionMessage()`

### Properties

#### `public string BiomeId { get; set; }`

Gets or sets the biome id.

#### `public int DangerTier { get; set; }`

Gets or sets site danger tier.

#### `public int DifficultyScore { get; set; }`

Gets or sets the numeric difficulty score (lower is easier).

#### `public string DifficultyTier { get; set; }`

Gets or sets the qualitative starting difficulty rating (Comfortable, Balanced, Hard).

#### `public bool IsEligible { get; set; }`

Gets or sets whether the site meets preferred starting-location criteria.

#### `public string Name { get; set; }`

Gets or sets the generated settlement name.

#### `public string[] Reasons { get; set; }`

Gets or sets human-readable factors explaining eligibility and difficulty.

#### `public int SettlementTier { get; set; }`

Gets or sets settlement tier (1 camp, 2 village, 3 town).

#### `public string SiteId { get; set; }`

Gets or sets the generated site id.

#### `public string SiteKind { get; set; }`

Gets or sets the site kind label.

#### `public string TemplateId { get; set; }`

Gets or sets the source site template id.

#### `public string ThemeId { get; set; }`

Gets or sets the worldgen theme id.

#### `public int X { get; set; }`

Gets or sets overland tile X coordinate.

#### `public int Y { get; set; }`

Gets or sets overland tile Y coordinate.

## `SubmitCharacterRepairChoiceRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Client request submitting one missing choice during character repair.

### Constructors

#### `public SubmitCharacterRepairChoiceRequest()`

### Properties

#### `public string ChoiceKey { get; set; }`

Gets or sets missing choice key.

#### `public Guid? GameId { get; set; }`

Gets or sets optional active campaign game id when repairing a character in a loaded session.

#### `public string[] Ids { get; set; }`

Gets or sets selected option ids.

#### `public Guid PlayerId { get; set; }`

Gets or sets owning player id.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets Vault character id.

## `SyncVaultCharacterRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request syncing campaign-local changes back to the vault.

### Constructors

#### `public SyncVaultCharacterRequest()`

### Properties

#### `public int BaseVersion { get; set; }`

Gets or sets base version of the campaign copy.

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets linked vault character id.

## `TagSaveRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Owner request to set or clear an owned save slot's tag.

### Constructors

#### `public TagSaveRequest()`

### Properties

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string SaveId { get; set; }`

Gets or sets save slot id.

#### `public string Tag { get; set; }`

Gets or sets tag text; blank clears the tag.

## `TransferLobbyHostRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request transferring host role.

### Constructors

#### `public TransferLobbyHostRequest()`

### Properties

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets current host id.

#### `public Guid TargetPlayerId { get; set; }`

Gets or sets target Player member id.

## `UnequipInventoryItemRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request unequipping an inventory item.

### Constructors

#### `public UnequipInventoryItemRequest()`

### Properties

#### `public Guid? CharacterId { get; set; }`

Gets or sets optional character id.

#### `public string EntryId { get; set; }`

Gets or sets entry id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public int? Slot { get; set; }`

Gets or sets optional equipment slot int value.

## `UninstallContentPackRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Host/admin request to uninstall a user-installed Content Pack.

### Constructors

#### `public UninstallContentPackRequest()`

### Properties

#### `public bool Force { get; set; }`

Gets or sets whether to proceed even when existing saves reference this pack.

#### `public string PackId { get; set; }`

Gets or sets pack id to uninstall.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `UninstallContentPackResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response to uninstalling a Content Pack.

### Constructors

#### `public UninstallContentPackResponse()`

### Properties

#### `public string? Code { get; set; }`

Gets or sets structured error or warning code.

#### `public string Message { get; set; }`

Gets or sets human-readable status or error message.

#### `public string PackId { get; set; }`

Gets or sets pack id.

#### `public string[] ReferencingSaveIds { get; set; }`

Gets or sets save ids that reference this pack.

#### `public bool Success { get; set; }`

Gets or sets whether uninstall succeeded.

## `UpdateDisplayNameRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request updating the authenticated player's display name (login username is unchanged).

### Constructors

#### `public UpdateDisplayNameRequest()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets the new display name.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `UpdateDisplayNameResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response after updating a profile display name.

### Constructors

#### `public UpdateDisplayNameResponse()`

### Properties

#### `public string DisplayName { get; set; }`

Gets or sets the persisted display name.

#### `public string FriendTag { get; set; }`

Gets or sets friend tag (unchanged unless explicitly requested).

#### `public string Message { get; set; }`

Gets or sets human-readable result/error message.

#### `public bool Success { get; set; }`

Gets or sets whether the update succeeded.

#### `public string Username { get; set; }`

Gets or sets login username (unchanged).

## `UpdateLobbySettingsRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request updating lobby settings.

### Constructors

#### `public UpdateLobbySettingsRequest()`

### Properties

#### `public Guid LobbyId { get; set; }`

Gets or sets lobby id.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

#### `public LobbySettingsMessage Settings { get; set; }`

Gets or sets new settings.

## `UseCharacterOptionRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request activating or configuring a structured choice option in combat or exploration.

### Constructors

#### `public UseCharacterOptionRequest()`

### Properties

#### `public string? DamageType { get; set; }`

Gets or sets optional damage type choice.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string? ItemId { get; set; }`

Gets or sets optional item id (Pact of the Blade weapon bond).

#### `public string OptionId { get; set; }`

Gets or sets option id (pact-of-the-blade, gaze-of-two-minds, gift-of-the-protectors, familiar-attack, investment-resistance).

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public Guid? TargetId { get; set; }`

Gets or sets optional target combatant/character id.

#### `public Guid[]? TargetIds { get; set; }`

Gets or sets optional target ids for multi-target option activations.

## `UseClassFeatureRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request activating a class or subclass feature in combat or exploration.

### Constructors

#### `public UseClassFeatureRequest()`

### Properties

#### `public string? Ability { get; set; }`

Gets or sets optional ability id.

#### `public int? Amount { get; set; }`

Gets or sets optional numeric amount.

#### `public string? DamageType { get; set; }`

Gets or sets optional damage type id.

#### `public string FeatureId { get; set; }`

Gets or sets feature id.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string? ItemId { get; set; }`

Gets or sets optional item id or entry id.

#### `public string? ObjectId { get; set; }`

Gets or sets optional scene object id (door/trap).

#### `public string? OptionId { get; set; }`

Gets or sets optional feature mode/option id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public string? SkillId { get; set; }`

Gets or sets optional skill id.

#### `public int[]? SlotLevels { get; set; }`

Gets or sets optional spell slot levels for feature recovery/conversion.

#### `public string? SpellId { get; set; }`

Gets or sets optional spell id (Divine Intervention, Favored Enemy, Memorize Spell).

#### `public Guid? TargetId { get; set; }`

Gets or sets optional single target character/combatant id.

#### `public Guid[]? TargetIds { get; set; }`

Gets or sets optional multiple target ids.

## `UseItemRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request using a consumable item (such as a Potion of Healing) in combat or exploration.

### Constructors

#### `public UseItemRequest()`

### Properties

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string ItemId { get; set; }`

Gets or sets item content id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

#### `public Guid? TargetId { get; set; }`

Gets or sets optional target character/combatant id (defaults to self).

## `UseToolRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to perform a general tool-use ability check with a carried tool item.

### Constructors

#### `public UseToolRequest()`

### Properties

#### `public int? Dc { get; set; }`

Gets or sets optional difficulty class (default 15).

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public string ItemId { get; set; }`

Gets or sets carried tool item id.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ValidateLoadOrderRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request to pre-validate a Campaign + ordered Mod stack before starting a lobby.

### Constructors

#### `public ValidateLoadOrderRequest()`

### Properties

#### `public string? CampaignId { get; set; }`

Gets or sets selected campaign id.

#### `public string[] ModPackIds { get; set; }`

Gets or sets ordered mod pack ids.

#### `public Guid PlayerId { get; set; }`

Gets or sets requesting player id.

## `ValidateLoadOrderResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response reporting stack validation results, load-order fingerprint, warnings, and errors.

### Constructors

#### `public ValidateLoadOrderResponse()`

### Properties

#### `public string[] Errors { get; set; }`

Gets or sets blocking validation errors.

#### `public string? Fingerprint { get; set; }`

Gets or sets composed load-order fingerprint.

#### `public bool Valid { get; set; }`

Gets or sets whether the load order is valid.

#### `public string[] Warnings { get; set; }`

Gets or sets non-blocking override/conflict warnings.

## `VaultCharacterCopiedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Event confirming a vault character copy was created.

### Constructors

#### `public VaultCharacterCopiedEvent()`

### Properties

#### `public VaultCharacterSummaryMessage Character { get; set; }`

Gets or sets newly created vault character summary.

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public Guid SourceVaultCharacterId { get; set; }`

Gets or sets source vault character id.

## `VaultCharacterDeletedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Event confirming a vault character was deleted.

### Constructors

#### `public VaultCharacterDeletedEvent()`

### Properties

#### `public bool Deleted { get; set; }`

Gets or sets whether deletion succeeded.

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public int UnlinkedCampaignCopies { get; set; }`

Gets or sets number of linked campaign copies detached before deletion.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets vault character id.

## `VaultCharacterRecoveredEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Event confirming a campaign character was restored into the Vault.

### Constructors

#### `public VaultCharacterRecoveredEvent()`

### Properties

#### `public Guid CampaignCharacterId { get; set; }`

Gets or sets campaign-local character id that was re-linked.

#### `public VaultCharacterSummaryMessage Character { get; set; }`

Gets or sets restored vault character summary.

#### `public Guid PlayerId { get; set; }`

Gets or sets owner player id.

#### `public string SourceId { get; set; }`

Gets or sets source id (game id for sessions, save id for saves).

#### `public string SourceKind { get; set; }`

Gets or sets source kind (session or save).

## `VaultCharacterSummaryMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Vault character summary DTO.

### Constructors

#### `public VaultCharacterSummaryMessage()`

### Properties

#### `public string? CampaignId { get; set; }`

Gets or sets campaign pack id associated with this vault copy.

#### `public string? CampaignName { get; set; }`

Gets or sets human-readable campaign name associated with this vault copy.

#### `public string ClassId { get; set; }`

Gets or sets class id.

#### `public long CreatedAtTicks { get; set; }`

Gets or sets creation UTC ticks.

#### `public int CurrentVersion { get; set; }`

Gets or sets current version.

#### `public bool IsBranch { get; set; }`

Gets or sets whether this row is a divergence branch copy.

#### `public bool IsCopy { get; set; }`

Gets or sets whether this row is an explicit copy created from another vault row.

#### `public bool IsLinked { get; set; }`

Gets or sets whether this vault copy is referenced by an existing campaign save.

#### `public bool IsOriginal { get; set; }`

Gets or sets whether this row is an original/master vault character.

#### `public bool IsOrphaned { get; set; }`

Gets or sets whether this branch is orphaned with no existing save link.

#### `public int Level { get; set; }`

Gets or sets level.

#### `public string[] LinkedSaveNames { get; set; }`

Gets or sets display names of existing campaign saves linked to this vault copy.

#### `public string Name { get; set; }`

Gets or sets name.

#### `public Guid? OriginVaultCharacterId { get; set; }`

Gets or sets original vault character id when this row is a divergence branch.

#### `public Guid OwnerPlayerId { get; set; }`

Gets or sets owner player id.

#### `public string? SourceSaveId { get; set; }`

Gets or sets most recent source save slot id that synced this copy.

#### `public string? SourceSaveName { get; set; }`

Gets or sets most recent source save display name.

#### `public string SpeciesId { get; set; }`

Gets or sets species id.

#### `public long UpdatedAtTicks { get; set; }`

Gets or sets update UTC ticks.

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets vault character id.

#### `public string? WorldName { get; set; }`

Gets or sets optional player-facing procedural world name.

## `VaultCharacterSyncedEvent`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Event indicating vault sync completed (possibly by creating a new branch).

### Constructors

#### `public VaultCharacterSyncedEvent()`

### Properties

#### `public bool BranchCreated { get; set; }`

Gets or sets whether a new branch copy was created.

#### `public Guid ResultVaultCharacterId { get; set; }`

Gets or sets resulting vault character id (branch id on divergence).

#### `public Guid VaultCharacterId { get; set; }`

Gets or sets original vault character id.

#### `public int Version { get; set; }`

Gets or sets new version.

## `VaultListResponse`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Response listing vault characters.

### Constructors

#### `public VaultListResponse()`

### Properties

#### `public VaultCharacterSummaryMessage[] Characters { get; set; }`

Gets or sets vault character summaries.

#### `public Guid PlayerId { get; set; }`

Gets or sets player id.

## `VoteSharedTimeActionRequest`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Request voting on a pending shared-time action.

### Constructors

#### `public VoteSharedTimeActionRequest()`

### Properties

#### `public Guid ActionId { get; set; }`

Gets or sets pending action id.

#### `public bool Approve { get; set; }`

Gets or sets whether the voter approves the action.

#### `public RestCharacterChoiceMessage[]? CharacterChoices { get; set; }`

Gets or sets per-character personal rest choices supplied by this voter when approving a rest proposal.

#### `public Guid GameId { get; set; }`

Gets or sets game id.

#### `public Guid PlayerId { get; set; }`

Gets or sets voting player id.

## `WireMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

MessagePack wire envelope wrapping typed request/response payloads with correlation id.

### Constructors

#### `public WireMessage()`

### Properties

#### `public byte[] Payload { get; set; }`

Gets or sets serialized MessagePack DTO payload.

#### `public Guid RequestId { get; set; }`

Gets or sets request correlation id.

#### `public string Type { get; set; }`

Gets or sets protocol DTO full type name.

## `WorldCreationSettingsMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Nested lobby world and pack creation settings.

### Constructors

#### `public WorldCreationSettingsMessage()`

### Properties

#### `public string? CampaignId { get; set; }`

Gets or sets campaign or generator pack id.

#### `public string[]? ModPackIds { get; set; }`

Gets or sets ordered mod pack ids.

#### `public WorldGenerationOptionsMessage? Options { get; set; }`

Gets or sets optional world generation slider overrides.

#### `public string? StartingSiteId { get; set; }`

Gets or sets optional chosen generated starting-site id for procedural worlds.

#### `public string? WorldName { get; set; }`

Gets or sets optional player-chosen name for a procedural generated world.

#### `public ulong? WorldSeed { get; set; }`

Gets or sets optional procedural world seed.

#### `public int WorldSize { get; set; }`

Gets or sets world size int value (0=Small,1=Medium,2=Large,3=ExtraLarge,4=Giant).

#### `public string? WorldgenPresetId { get; set; }`

Gets or sets optional worldgen preset id.

#### `public string? WorldgenThemeId { get; set; }`

Gets or sets optional worldgen theme id.

## `WorldGenerationOptionsMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Optional procedural world generation slider overrides.

### Constructors

#### `public WorldGenerationOptionsMessage()`

### Properties

#### `public int? FactionCount { get; set; }`

Gets or sets optional generated faction count override (clamped 2-12).

#### `public double? HazardIntensity { get; set; }`

Gets or sets environmental hazard severity/frequency in [0.0, 1.0].

#### `public int? MaxDangerTier { get; set; }`

Gets or sets maximum regional danger tier in [1, 20].

#### `public double? MoistureBias { get; set; }`

Gets or sets global moisture shift in [-1.0, 1.0].

#### `public double? MonsterAbundance { get; set; }`

Gets or sets hostile travel encounter abundance in [0.0, 1.0].

#### `public bool? MultiClimateWorld { get; set; }`

Gets or sets whether biomes blend across all loaded themes by climate.

#### `public double? RiverDensity { get; set; }`

Gets or sets river network abundance in [0.0, 1.0].

#### `public double? RoadDensity { get; set; }`

Gets or sets road and trail interconnectivity in [0.0, 1.0].

#### `public double? Ruggedness { get; set; }`

Gets or sets terrain relief / mountain ruggedness in [0.0, 1.0].

#### `public double? SettlementDensity { get; set; }`

Gets or sets settlement abundance in [0.0, 1.0].

#### `public double? SiteDensity { get; set; }`

Gets or sets adventure site abundance in [0.0, 1.0].

#### `public double? TemperatureBias { get; set; }`

Gets or sets global temperature shift in [-1.0, 1.0].

#### `public double? WaterCoverage { get; set; }`

Gets or sets target ocean coverage fraction in [0.0, 0.70].

#### `public double? WildlifeAbundance { get; set; }`

Gets or sets wilderness wildlife abundance in [0.0, 1.0].

## `WorldgenPresetMessage`

- **Assembly:** `Engine.Protocol`
- **Kind:** `public sealed class`

Generator pack worldgen preset summary.

### Constructors

#### `public WorldgenPresetMessage()`

### Properties

#### `public string Description { get; set; }`

Gets or sets preset description.

#### `public string Id { get; set; }`

Gets or sets preset id.

#### `public string Name { get; set; }`

Gets or sets preset display name.

#### `public ulong? Seed { get; set; }`

Gets or sets optional preset fixed world seed.

#### `public string ThemeId { get; set; }`

Gets or sets preset default worldgen theme id.

