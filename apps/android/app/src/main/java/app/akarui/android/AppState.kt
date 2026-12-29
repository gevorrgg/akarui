package app.akarui.android

import android.content.Context
import java.time.LocalDate
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import app.akarui.android.audio.EffectSounds
import app.akarui.android.audio.JapaneseSpeech
import app.akarui.android.data.DevicePreferences
import app.akarui.android.data.ProgressDatabase
import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.EngineJson
import app.akarui.android.protocol.HomeState
import app.akarui.android.protocol.Settings
import app.akarui.android.protocol.SettingsState
import app.akarui.android.protocol.SettingsValues
import app.akarui.android.protocol.SyncResult
import app.akarui.android.protocol.arguments
import app.akarui.android.sync.FolderSync
import app.akarui.android.ui.theme.DesignTokens
import app.akarui.android.ui.theme.AkaruiAppearance
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject

/** A failure the learner should know about: what they were doing, and what went wrong. */
data class AppProblem(val action: String, val reason: String)

/** Whether the app is still opening, could not open, or is ready. */
sealed interface StartupState {
    data object Opening : StartupState
    data class Failed(val message: String) : StartupState
    data object Ready : StartupState
}

/**
 * What every screen shares: the engine, the saved progress, the settings, speech and sync. One
 * per app, made by [AkaruiApplication]. Screens ask the engine through it and observe its flows.
 */
class AppState(
    context: Context,
    readingHistory: app.akarui.android.reading.ReadingHistory? = null,
    private val onProgressSaved: ((EngineConnection) -> Unit)? = null,
    openDatabase: (Context) -> ProgressDatabase = { ProgressDatabase.open(it) },
) {
    private val appContext = context.applicationContext

    val database: ProgressDatabase by lazy { openDatabase(appContext) }
    val preferences = DevicePreferences(appContext)
    val speech = JapaneseSpeech(appContext)
    val effects = EffectSounds()
    internal val marks = MarkActions(this)
    internal val identity = LearnerIdentityStore()
    /** Whether a page has the whole screen, without the navigation bar or rail (the reader). */
    var hidesNavigation by mutableStateOf(false)

    /** The page to open at launch, in debug checks (MainActivity). */
    var launchPage: String? = null

    /** The reading library and history, opened the first time Reading is shown. */
    val reading by lazy { app.akarui.android.reading.ReadingState(appContext, readingHistory) }
    val tokens: DesignTokens by lazy { DesignTokens.load(appContext.assets) }
    private val folderSync = FolderSync(appContext)

    /** Klee One, the textbook hand that ships with every Akarui; the gothic choice is the system font. */
    private val textbookFont: FontFamily by lazy { FontFamily(Font("fonts/klee-one.ttf", appContext.assets)) }

    lateinit var engine: EngineConnection
        private set

    private val startupFlow = MutableStateFlow<StartupState>(StartupState.Opening)
    val startup: StateFlow<StartupState> = startupFlow.asStateFlow()

    private val settingsFlow = MutableStateFlow<Settings?>(null)
    val settings: StateFlow<Settings?> = settingsFlow.asStateFlow()

    /** A ready-to-use schema from startup. Controls update its values without re-reading every section. */
    internal var settingsPage by mutableStateOf<SettingsState?>(null)
        private set
    private var dashboardDay = LocalDate.now()

    /** Invalidate the same projections used by Learn and My Path, without changing progress. */
    fun refreshStudyDay(today: LocalDate = LocalDate.now()) {
        if (dashboardDay == today) return
        dashboardDay = today
        openingHome = null
        progressVersionFlow.value += 1
    }

    private var openedAt = 0L
    @Volatile private var openingHome: HomeState? = null
    internal val firstDashboard: HomeState?
        get() = openingHome?.takeIf { System.currentTimeMillis() / 60_000L == openedAt }

    /** Cards follows the study script initially. Lessons has its own browsing state, including My Path. */
    var libraryScript by mutableStateOf("kanji")

    /** Reuse the startup response rather than asking for a new study plan on every tab change. */
    var libraryScripts: List<Choice> = emptyList()
        private set

    private val appearanceFlow = MutableStateFlow<AkaruiAppearance?>(null)
    val appearance: StateFlow<AkaruiAppearance?> = appearanceFlow.asStateFlow()

    /** Goes up when progress or the automatic course changes, so pages reload. */
    private val progressVersionFlow = MutableStateFlow(0)
    val progressVersion: StateFlow<Int> = progressVersionFlow.asStateFlow()

    /** Goes up whenever a session type is chosen, changed, copied or deleted, so Learn and Exercises agree. */
    private val sessionTypesVersionFlow = MutableStateFlow(0)
    val sessionTypesVersion: StateFlow<Int> = sessionTypesVersionFlow.asStateFlow()

    fun sessionTypesChanged() {
        openingHome = null
        sessionTypesVersionFlow.value += 1
    }

    /** The failure being shown, if any. Nothing the learner asked for fails silently. */
    private val problemFlow = MutableStateFlow<AppProblem?>(null)
    val problem: StateFlow<AppProblem?> = problemFlow.asStateFlow()

    internal var lastSyncedAt by mutableStateOf(preferences.lastSyncedAt)
        private set

    /** Why the last automatic sync failed; shown with the sync settings rather than interrupting. */
    private val syncProblemFlow = MutableStateFlow<String?>(null)
    val syncProblem: StateFlow<String?> = syncProblemFlow.asStateFlow()

    private var deviceIsDark = false
    private var engineHasAudio = false

    /** Runs something the learner asked for; if it fails, says so instead of failing silently or crashing. */
    suspend fun <Value> attempt(action: String, work: suspend () -> Value): Value? {
        return try {
            work()
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            report(error, action)
            null
        }
    }

    fun report(error: Throwable, action: String) {
        problemFlow.value = AppProblem(action, error.message ?: error.toString())
    }

    fun dismissProblem() {
        problemFlow.value = null
    }

    /** Syncs on opening and on leaving the app; a failure is kept for the sync settings to show. */
    suspend fun syncInBackground() {
        if (startupFlow.value != StartupState.Ready) {
            return
        }

        try {
            syncIfConfigured()
            syncProblemFlow.value = null
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            syncProblemFlow.value = error.message ?: error.toString()
        }
    }

    suspend fun start(deviceIsDark: Boolean) {
        if (startupFlow.value == StartupState.Ready) {
            return
        }

        this.deviceIsDark = deviceIsDark

        try {
            engineHasAudio = speech.isAvailable
            val (connection, home) = EngineConnection.start(appContext.assets, database.progress(), engineHasAudio) { saved ->
                // A restore, background sync or quick edit can commit before Learn first appears.
                // Never seed the page from an older open response after any such transaction.
                openingHome = null
                onProgressSaved?.invoke(saved)
            }
            engine = connection
            val dashboard = withContext(Dispatchers.Default) { EngineJson.decodeFromJsonElement(HomeState.serializer(), home) }
            libraryScripts = dashboard.scripts
            openedAt = System.currentTimeMillis() / 60_000L
            openingHome = dashboard
            refreshSettings()
            identity.refresh(engine)
            startupFlow.value = StartupState.Ready
        } catch (error: Exception) {
            startupFlow.value = StartupState.Failed(error.message ?: error.toString())
        }
    }

    /** Android may finish connecting to TTS after engine startup. Refresh available exercises, not progress. */
    suspend fun updateAudioAvailability(available: Boolean) {
        if (available == engineHasAudio) return
        attempt("Updating Japanese speech") {
            engine.send("audio.set", arguments("hasAudio" to available))
            engineHasAudio = available
            openingHome = null
            progressVersionFlow.value += 1
        }
    }

    private suspend fun refreshSettings() {
        val page = withContext(Dispatchers.Default) { engine.send("settings", arguments(), SettingsState.serializer()) }
        settingsPage = page
        useSettings(EngineJson.decodeFromJsonElement(Settings.serializer(), page.values))
    }

    internal fun applySettingsValues(values: JsonObject) {
        settingsPage = settingsPage?.copy(values = values)
        openingHome = null
        useSettings(EngineJson.decodeFromJsonElement(Settings.serializer(), values))
    }

    private fun useSettings(settings: Settings) {
        if (settingsFlow.value?.study?.script != settings.study.script) {
            libraryScript = settings.study.script
        }
        settingsFlow.value = settings
        appearanceFlow.value = createAppearance(settings)
    }

    private fun createAppearance(settings: Settings): AkaruiAppearance {
        val appearance = settings.appearance
        val isDark = when (appearance.colorMode) {
            "dark" -> true
            "light" -> false
            else -> deviceIsDark
        }

        val characterFont = if (appearance.characterFont == "gothic") FontFamily.Default else textbookFont

        return AkaruiAppearance(
            colors = tokens.colors(appearance.palette, isDark),
            characterFont = characterFont,
            characterSize = tokens.characterSize(appearance.characterSize),
            canvasSize = tokens.canvasSize(settings.drawing.canvasSize),
            isCompact = appearance.layout == "compact",
            usesAnimations = appearance.usesAnimations,
        )
    }

    /** The system switched between light and dark. */
    fun useDeviceDarkMode(isDark: Boolean) {
        val hasChanged = deviceIsDark != isDark
        deviceIsDark = isDark
        val currentSettings = settingsFlow.value

        if (hasChanged && currentSettings != null) {
            appearanceFlow.value = createAppearance(currentSettings)
        }
    }

    /** Changes one setting; the engine checks it and returns all values as they now are. */
    suspend fun changeSetting(group: String, key: String, value: JsonElement): JsonObject {
        val result = engine.send("settings.change", arguments("group" to group, "key" to key, "value" to value), SettingsValues.serializer())
        applySettingsValues(result.values)

        return result.values
    }

    /** The engine can advance the study script as part of a progress change. */
    suspend fun reloadAfterProgressChange() {
        refreshSettings()
        openingHome = null
        marks.invalidate()
        progressVersionFlow.value += 1
    }

    /** Replacing the entire learner may also change their photo. Ordinary practice never reloads it. */
    internal suspend fun reloadAfterImport() {
        identity.refresh(engine)
        reloadAfterProgressChange()
        // An open exercise editor can keep its profile ID while the stored options change.
        sessionTypesChanged()
    }

    suspend fun home(): HomeState = engine.send("home", arguments(), HomeState.serializer())

    fun speak(text: String) {
        val sound = settingsFlow.value?.sound ?: return
        speech.speak(text, sound.speed, sound.repetitions, sound.voiceName)
    }

    fun playEffect(effectName: String?) {
        val playsEffects = settingsFlow.value?.sound?.playsEffects ?: false

        if (effectName != null && playsEffects) {
            effects.play(effectName)
        }
    }

    suspend fun syncIfConfigured(): SyncResult? {
        val folder = preferences.syncFolder

        if (folder.isNullOrEmpty()) {
            return null
        }

        marks.awaitWrites()
        val result = folderSync.sync(engine, folder, preferences.deviceId, onProgressChanged = ::reloadAfterImport)
        lastSyncedAt = System.currentTimeMillis()
        preferences.lastSyncedAt = lastSyncedAt
        syncProblemFlow.value = null

        return result
    }
}
