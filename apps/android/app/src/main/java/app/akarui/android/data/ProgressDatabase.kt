package app.akarui.android.data

import android.content.Context
import androidx.room.ColumnInfo
import androidx.room.Dao
import androidx.room.Database
import androidx.room.Entity
import androidx.room.Index
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.room.Transaction
import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

/*
 * The learner's progress, in the same four tables as on the desktop (see ProgressDatabase.cs):
 * one row per character and one per word with its progress as the engine wrote it, one row of
 * general progress, and every review ever made. Content never lives here; it ships with the app.
 */

@Entity(tableName = "characters")
data class CharacterRow(
    @PrimaryKey val symbol: String,
    val progress: String,
)

@Entity(tableName = "words")
data class WordRow(
    @PrimaryKey val text: String,
    val progress: String,
)

@Entity(tableName = "general")
data class GeneralRow(
    @PrimaryKey val id: Int = 1,
    val data: String,
)

@Entity(tableName = "reviews", indices = [Index(value = ["reviewed_at"], name = "reviews_by_time")])
data class ReviewRow(
    @PrimaryKey(autoGenerate = true) val id: Long = 0,
    val symbol: String,
    val skill: String,
    @ColumnInfo(name = "exercise_id") val exerciseId: String,
    val score: Double,
    @ColumnInfo(name = "reviewed_at") val reviewedAt: Long,
)

@Dao
interface ProgressDao {
    @Query("SELECT * FROM characters")
    fun allCharacters(): List<CharacterRow>

    @Query("SELECT * FROM words")
    fun allWords(): List<WordRow>

    @Query("SELECT * FROM general WHERE id = 1")
    fun general(): GeneralRow?

    @Query("SELECT * FROM reviews ORDER BY id")
    fun allReviews(): List<ReviewRow>

    @Query("SELECT COUNT(*) FROM reviews")
    fun reviewCount(): Int

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    fun saveCharacter(row: CharacterRow)

    @Query("DELETE FROM characters WHERE symbol = :symbol")
    fun deleteCharacter(symbol: String)

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    fun saveWord(row: WordRow)

    @Query("DELETE FROM words WHERE text = :text")
    fun deleteWord(text: String)

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    fun saveGeneral(row: GeneralRow)

    @Insert
    fun addReviews(rows: List<ReviewRow>)

    @Query("DELETE FROM characters")
    fun deleteAllCharacters()

    @Query("DELETE FROM words")
    fun deleteAllWords()

    @Query("DELETE FROM reviews")
    fun deleteAllReviews()

    @Query("DELETE FROM general")
    fun deleteGeneral()

    /** Applies all changes of one engine response together, or none of them. */
    @Transaction
    fun applyTogether(changes: List<ProgressChange>) {
        changes.forEach { change -> change.applyTo(this) }
    }
}

/** Version 2 remembers words too. Nothing else changes, so everything saved before stays as it was. */
internal val AddWordsTable = object : Migration(1, 2) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("CREATE TABLE IF NOT EXISTS `words` (`text` TEXT NOT NULL, `progress` TEXT NOT NULL, PRIMARY KEY(`text`))")
    }
}

/**
 * Each new version adds a Migration above; Room refuses to open a database from a newer app
 * instead of guessing, as the desktop does.
 */
@Database(entities = [CharacterRow::class, WordRow::class, GeneralRow::class, ReviewRow::class], version = 2, exportSchema = true)
abstract class ProgressDatabase : RoomDatabase() {
    abstract fun progress(): ProgressDao

    companion object {
        /** @param fileName Another file than the learner's own, for the tests. */
        fun open(context: Context, fileName: String = "progress.db"): ProgressDatabase {
            return Room.databaseBuilder(context, ProgressDatabase::class.java, fileName)
                .addMigrations(AddWordsTable)
                .setJournalMode(JournalMode.WRITE_AHEAD_LOGGING)
                .build()
        }
    }
}
