package app.akarui.android.widget

import android.os.Build
import android.os.Parcel
import androidx.room.Room
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.data.ProgressDatabase
import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.EngineJson
import app.akarui.android.protocol.MarkLookup
import app.akarui.android.protocol.arguments
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith

/** No launcher ids are allocated, and no study database or existing widget is modified. */
@RunWith(AndroidJUnit4::class)
class WidgetSnapshotTest {
    private val context = InstrumentationRegistry.getInstrumentation().targetContext

    @Test fun freshConfigurationReadsAnIsolatedLearnerWithoutSavingOpenOrMigrationChanges() = runBlocking {
        val database = Room.inMemoryDatabaseBuilder(context, ProgressDatabase::class.java).build()
        val progress = database.progress()
        try {
            EngineConnection.readWidgetSnapshot(context.assets, progress)
            assertNull(progress.general())
            val (engine, _) = EngineConnection.start(context.assets, progress, false)
            try {
                engine.send("deck.create", arguments("name" to "Morning", "script" to "hiragana", "symbols" to "きゃきゅきょ"))
                engine.send("character.mark-known", arguments("symbol" to "食"))
                engine.send("character.repeat-often", arguments("symbol" to "食", "isRepeated" to true))
                val lookup = arguments("kind" to "word", "text" to "美しい")
                val word = checkNotNull(engine.send("marks.get", lookup, MarkLookup.serializer()).mark)
                engine.send("deck.create", arguments("name" to "Adjectives", "script" to "words", "wordIds" to listOf(word.id)))
                for (field in listOf("difficult", "saved")) {
                    engine.send("marks.set", arguments("id" to word.id, "field" to field, "value" to true))
                }
            } finally {
                engine.close()
            }
            val before = listOf(progress.general(), progress.allCharacters(), progress.allWords(), progress.allReviews())
            val snapshot = EngineConnection.readWidgetSnapshot(context.assets, progress)
            val decks = EngineJson.decodeFromJsonElement(WidgetDecks.serializer(), snapshot)
            assertEquals(listOf("きゃ", "きゅ", "きょ"), decks.sources.single { it.name == "Morning · Hiragana" }.symbols)
            val vocabulary = decks.sources.single { it.name == "Adjectives · Words" }
            assertTrue(vocabulary.words)
            assertEquals(listOf("美しい"), vocabulary.symbols)
            assertEquals(listOf("食"), decks.sources.single { it.id == "difficult" }.symbols)
            for (id in listOf("saved-words", "difficult-words")) {
                val source = decks.sources.single { it.id == id }
                assertTrue(source.words)
                assertEquals(listOf("美しい"), source.symbols)
                assertEquals("うつくしい", decks.answersFor(source).getValue("美しい").reading)
            }
            assertEquals(setOf("美しい"), decks.wordCards.keys)
            assertTrue(decks.sources.single { it.id == "saved-characters" }.symbols.isEmpty())
            assertEquals(before, listOf(progress.general(), progress.allCharacters(), progress.allWords(), progress.allReviews()))

            // A removed mark changes that dynamic source, never the user's lesson or word memory.
            val (reopened, _) = EngineConnection.start(context.assets, progress, false)
            try {
                for (field in listOf("saved", "difficult")) {
                    reopened.send("marks.set", arguments("id" to "word:美しい", "field" to field, "value" to false))
                }
            } finally {
                reopened.close()
            }
            val changed = EngineConnection.readWidgetSnapshot(context.assets, progress)
            val updated = EngineJson.decodeFromJsonElement(WidgetDecks.serializer(), changed)
            assertEquals(vocabulary, updated.sources.single { it.id == vocabulary.id })
            assertTrue(updated.sources.single { it.id == "saved-words" }.symbols.isEmpty())
            assertTrue(updated.sources.single { it.id == "difficult-words" }.symbols.isEmpty())
            assertTrue(progress.allWords().isEmpty())
        } finally {
            database.close()
        }
    }

    @Test fun largeSourcesFitIntoALauncherUpdateAndTheCatalogIsInTheApk() {
        val catalog = WidgetStore(context).catalog
        assertEquals("kya", catalog.cards.getValue("キャ").text)
        val mountain = catalog.cards.getValue("山")
        assertTrue("サン" in mountain.on)
        assertTrue("やま" in mountain.kun)
        val source = catalog.sources.maxBy { it.symbols.size }
        assertTrue(source.symbols.size > 1000)
        if (Build.VERSION.SDK_INT < 31) return
        val cursor = DeckCursor(source.id, true).reconcile(source)
        val views = DeckViews(context, -1, cursor, catalog.cards).render(source)
        val parcel = Parcel.obtain()
        try {
            views.writeToParcel(parcel, 0)
            assertTrue("Widget parcel: ${parcel.dataSize()} bytes", parcel.dataSize() < 400_000)
        } finally {
            parcel.recycle()
        }
    }
}
