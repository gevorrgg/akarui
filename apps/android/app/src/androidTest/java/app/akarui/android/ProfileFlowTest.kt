package app.akarui.android

import android.accessibilityservice.AccessibilityService
import android.graphics.Bitmap
import android.graphics.Color
import android.media.ExifInterface
import androidx.compose.ui.graphics.toPixelMap
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.StateRestorationTester
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.protocol.BackupExport
import app.akarui.android.protocol.SyncResult
import app.akarui.android.protocol.PracticeLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.AkaruiApp
import app.akarui.android.ui.profile.encodeProfilePhoto
import app.akarui.android.ui.exercises.exerciseGlyph
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.JsonPrimitive
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Exercise Profile against the same QuickJS and Room transaction as the app, never a real profile. */
@RunWith(AndroidJUnit4::class)
class ProfileFlowTest {
    @get:Rule val compose = createComposeRule()

    @Test
    fun newNameIsOnlyCommittedBySave() = TestLearner().use { learner ->
        val state = learner.state
        val original = checkNotNull(state.identity.current)
        val before = runBlocking { state.home() }
        assertNotNull(original.avatar)
        compose.setContent { AkaruiApp(state) }
        await(hasText("Profile") and hasClickAction()).performClick()
        await(hasText("Study Days"))
        compose.onRoot().saveLearningScreenshot("profile")
        val bounds = learningWindowBounds()
        await(hasTestTag("Edit Profile")).performClick()
        await(hasTestTag("Profile name")).assertTextContains(original.identity.name)
        compose.onNodeWithText("Edit Profile").saveLearningScreenshot("profile-editor", isModal = true, appBounds = bounds)
        compose.onNodeWithContentDescription("Suggest a name").performClick()
        await(hasTestTag("Profile name") and !hasText(original.identity.name))
        compose.onNodeWithText("Cancel").performClick()
        compose.waitForIdle()
        assertSame(original, state.identity.current)
        await(hasTestTag("Edit Profile")).performClick()
        await(hasTestTag("Profile name")).performTextReplacement("  ")
        compose.onNodeWithText("Save").assertIsNotEnabled()
        compose.onNodeWithTag("Profile name").performTextReplacement("Kobayashi")
        compose.onNodeWithText("Save").performClick()
        await(hasTestTag("Edit Profile") and hasText("Kobayashi"))
        assertSame(original.avatar, state.identity.current?.avatar)
        val after = runBlocking { state.home() }
        assertEquals(before.quickPractice.map { it.id }, after.quickPractice.map { it.id })
        assertEquals(before.today, after.today)
        assertEquals(before.profile, after.profile)
    }

    @Test
    fun levelsDisclosureSurvivesRecreationAndRestoresTheEntireBreakdown() = TestLearner().use { learner ->
        learner.state.launchPage = "Profile"
        val restoration = StateRestorationTester(compose)
        restoration.setContent { AkaruiApp(learner.state) }
        val header = hasText("Scripts and JLPT levels") and hasClickAction()
        val expanded = SemanticsMatcher.expectValue(SemanticsProperties.StateDescription, "Expanded")
        val collapsed = SemanticsMatcher.expectValue(SemanticsProperties.StateDescription, "Collapsed")
        await(header and expanded).performScrollTo().performClick()
        await(header and collapsed)
        compose.waitForIdle()
        compose.onNodeWithText("Everyday words").assertDoesNotExist()
        compose.onNodeWithText("Study Days").assertExists()
        restoration.emulateSavedInstanceStateRestore()
        await(header and collapsed).performScrollTo().performClick()
        await(header and expanded)
        compose.waitForIdle()
        compose.onNodeWithText("Everyday words").assertExists()
        compose.onNodeWithText("Words with kanji").assertExists()
        assertEquals(1, compose.onAllNodes(header).fetchSemanticsNodes().size)
    }

    @Test
    fun backRestoresProfileAndItsScrollAfterSettingsAndExercises() = TestLearner().use { learner ->
        val state = learner.state
        runBlocking {
            state.engine.send("kana.mark-known", arguments("script" to "hiragana"))
            state.reloadAfterProgressChange()
        }
        state.launchPage = "Profile"
        compose.setContent { AkaruiApp(state) }
        await(hasText("Study Days"))
        compose.onRoot().saveLearningScreenshot("profile-progress")
        compose.onNodeWithContentDescription("Settings").performClick()
        await(hasText("Theme"))
        compose.onNodeWithText("Backup").assertDoesNotExist()
        compose.onRoot().saveLearningScreenshot("general-settings")
        compose.onNodeWithContentDescription("Back to Profile").performClick()
        val exercises = hasText("Exercises") and hasClickAction()
        await(exercises).performScrollTo()
        compose.waitForIdle()
        for (operation in listOf("Backup", "Restore", "Sync")) compose.onNode(hasText(operation) and hasClickAction()).assertExists()
        compose.onRoot().saveLearningScreenshot("profile-data")
        val originalTop = compose.onNode(exercises).getBoundsInRoot().top
        compose.onNode(exercises).performClick()
        await(hasText("Sessions"))
        compose.onNode(hasText("Profile") and hasClickAction()).assertIsSelected()
        compose.onRoot().saveLearningScreenshot("exercises")
        compose.onNodeWithContentDescription("Exercise Settings").performClick()
        await(hasText("Recall from memory"))
        compose.onRoot().saveLearningScreenshot("exercise-settings")
        systemBack()
        await(hasText("Sessions"))
        systemBack()
        await(hasText("Study Days"))
        compose.waitForIdle()
        compose.onRoot().saveLearningScreenshot("profile-return")
        compose.onNode(exercises).assertIsDisplayed()
        assertEquals(originalTop.value, compose.onNode(exercises).getBoundsInRoot().top.value, 2f)
    }

    @Test
    fun originalImageIsReducedAndTheChosenPhotoSurvivesASuggestionAndRestart() = TestLearner().use { learner ->
        val original = checkNotNull(learner.state.identity.current).identity
        val source = Bitmap.createBitmap(1200, 600, Bitmap.Config.ARGB_8888)
        source.eraseColor(Color.BLUE)
        val photo = encodeProfilePhoto(source, ExifInterface.ORIENTATION_ROTATE_90)
        source.recycle()
        assertTrue(photo.length < 128 * 1024)
        runBlocking {
            val state = learner.state
            state.identity.save(state.engine, original, original.copy(photo = photo))
            val saved = checkNotNull(state.identity.current)
            assertEquals(256, saved.avatar?.height)
            assertEquals(256, saved.avatar?.width)
            val suggestion = state.identity.suggest(state.engine, original.name)
            assertNotEquals(original.name, suggestion.name)
            state.identity.save(state.engine, saved.identity, suggestion.copy(photo = photo))
            assertSame(saved.avatar, state.identity.current?.avatar)
        }
        learner.restart()
        val state = learner.state
        val saved = checkNotNull(state.identity.current)
        assertEquals(photo, saved.identity.photo)
        assertNotEquals(original.name, saved.identity.name)
        state.launchPage = "Profile"
        compose.setContent { AkaruiApp(state) }
        await(hasTestTag("Edit Profile")).performClick()
        await(hasText("Remove Photo")).performClick()
        compose.onNodeWithText("Save").performClick()
        compose.waitUntil(10_000) { state.identity.current?.identity?.photo == null }
        assertNotNull(state.identity.current?.avatar)
        assertNotSame(saved.avatar, state.identity.current?.avatar)
    }

    @Test
    fun removingAPhotoAfterRecreationDoesNotWriteBackAStaleSyncedName() = TestLearner().use { learner ->
        val state = learner.state
        val original = checkNotNull(state.identity.current).identity
        val source = Bitmap.createBitmap(256, 256, Bitmap.Config.ARGB_8888)
        val photo = encodeProfilePhoto(source, ExifInterface.ORIENTATION_NORMAL)
        source.recycle()
        runBlocking { state.identity.save(state.engine, original, original.copy(photo = photo)) }
        assertEquals(photo, state.identity.current?.identity?.photo)
        state.launchPage = "Profile"
        val restoration = StateRestorationTester(compose)
        restoration.setContent { AkaruiApp(state) }
        await(hasText("Study Days"))
        await(hasTestTag("Edit Profile")).assertIsDisplayed().performClick()
        await(hasTestTag("Profile name")).assertTextContains(original.name)
        await(hasText("Remove Photo")).performClick()

        // Mimic the notifications from another device, first before and then during a save.
        runBlocking {
            state.engine.send("identity.save", arguments("name" to "Synced while editing"))
            state.identity.refresh(state.engine)
        }
        restoration.emulateSavedInstanceStateRestore()
        await(hasTestTag("Profile name") and hasText("Synced while editing"))
        compose.onNodeWithText("Remove Photo").assertDoesNotExist()
        runBlocking {
            // The store hasn't yet received this latest merged name when the learner hits Save.
            state.engine.send("identity.save", arguments("name" to "Just merged"))
        }
        compose.onNodeWithText("Save").performClick()
        compose.waitUntil(10_000) { state.identity.current?.identity?.photo == null }
        assertEquals("Just merged", state.identity.current?.identity?.name)
    }

    @Test
    fun oldBackupKeepsTheLocalNameAndSyncRestoresAnEditedNameAlongsideKana() = TestLearner().use { learner ->
        val state = learner.state
        val original = checkNotNull(state.identity.current).identity
        runBlocking {
            state.engine.send("kana.mark-known", arguments("script" to "hiragana"))
            val backup = state.engine.send("backup.export", arguments(), BackupExport.serializer())
            val oldBackup = JSONObject(backup.text).apply { getJSONObject("general").remove("identity") }
            state.identity.save(state.engine, original, original.copy(name = "Night Lantern"))
            state.engine.send("backup.import", arguments("text" to oldBackup.toString()))
            state.reloadAfterImport()
            assertEquals("Night Lantern", state.identity.current?.identity?.name)
            val editedSnapshot = state.engine.send("sync.merge", arguments(), SyncResult.serializer()).deviceFileText
            state.engine.send("backup.import", arguments("text" to backup.text))
            state.reloadAfterImport()
            assertEquals(original, state.identity.current?.identity)

            // Reuse an exported device snapshot: no real sync folder or user profile is involved.
            val merged = state.engine.send("sync.merge", arguments("texts" to listOf(editedSnapshot)), SyncResult.serializer())
            assertTrue(merged.hasChanges)
            state.reloadAfterImport()
            assertEquals("Night Lantern", state.identity.current?.identity?.name)
        }
        learner.restart()
        assertEquals("Night Lantern", learner.state.identity.current?.identity?.name)
        assertEquals("katakana", runBlocking { learner.state.home() }.script)
    }

    @Test
    fun anOpenExerciseEditorRefreshesOnImportWithTheSameTrainingProfileId() = TestLearner().use { learner ->
        val state = learner.state
        val backup = runBlocking {
            val original = state.engine.send("backup.export", arguments(), BackupExport.serializer())
            val harder = arguments("id" to state.home().profile.id, "difficulty" to "hard")
            state.engine.send("profile.save", arguments("profile" to harder))
            original
        }
        state.launchPage = "Exercises"
        compose.setContent { AkaruiApp(state) }
        await(hasContentDescription("Exercise Settings")).performClick()
        await(hasContentDescription("Difficulty, Hard"))
        runBlocking {
            state.engine.send("backup.import", arguments("text" to backup.text))
            state.reloadAfterImport()
        }
        await(hasContentDescription("Difficulty, Adapts to you"))
        compose.onNodeWithContentDescription("Difficulty, Hard").assertDoesNotExist()
    }

    @Test
    fun actualExerciseIdsHaveDedicatedGlyphsAndRecolourInPlace() = TestLearner().use { learner ->
        val state = learner.state
        val library = runBlocking { state.engine.send("quick.list", arguments(), PracticeLibrary.serializer()) }
        for (exercise in library.choices) {
            assertNotEquals("Missing icon for ${exercise.id}", exerciseGlyph("custom"), exerciseGlyph(exercise.id))
        }
        assertSame(exerciseGlyph("reader"), exerciseGlyph("on-choice"))
        assertSame(exerciseGlyph("reader"), exerciseGlyph("kun-choice"))
        state.launchPage = "Exercises"
        compose.setContent { AkaruiApp(state) }
        val row = await(hasText("Smart session") and hasClickAction())
        fun checkAccent() {
            compose.waitForIdle()
            val accent = checkNotNull(state.appearance.value).colors.accent
            val pixels = row.captureToImage().toPixelMap()
            // The first icon is left of its label. Sample solid pixels, not antialiased edges.
            val hasTint = (0 until pixels.width / 4).any { column ->
                (0 until pixels.height).any { line ->
                    val colour = pixels[column, line]
                    kotlin.math.abs(colour.red - accent.red) < 0.04f &&
                        kotlin.math.abs(colour.green - accent.green) < 0.04f &&
                        kotlin.math.abs(colour.blue - accent.blue) < 0.04f
                }
            }
            assertTrue("The Smart session icon should use the current palette", hasTint)
        }
        checkAccent()
        runBlocking {
            state.changeSetting("appearance", "colorMode", JsonPrimitive("dark"))
            state.changeSetting("appearance", "palette", JsonPrimitive("matcha"))
        }
        checkAccent()
        compose.onRoot().saveLearningScreenshot("exercises-dark")
    }

    private fun systemBack() {
        compose.waitForIdle()
        assertTrue(InstrumentationRegistry.getInstrumentation().uiAutomation.performGlobalAction(AccessibilityService.GLOBAL_ACTION_BACK))
    }

    private fun await(matcher: SemanticsMatcher): SemanticsNodeInteraction {
        compose.waitUntil(15_000) { compose.onAllNodes(matcher).fetchSemanticsNodes().isNotEmpty() }
        return compose.onNode(matcher)
    }
}
