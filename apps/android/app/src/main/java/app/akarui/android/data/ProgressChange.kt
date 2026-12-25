package app.akarui.android.data

import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.double
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlinx.serialization.json.long

/**
 * One change to the saved progress, as the engine reports it with every response. The host saves
 * them before handing the result to the interface, so nothing shown is ever unsaved.
 */
sealed interface ProgressChange {
    fun applyTo(dao: ProgressDao)

    data class SaveCharacter(val progress: JsonObject) : ProgressChange {
        override fun applyTo(dao: ProgressDao) {
            val symbol = progress.getValue("symbol").jsonPrimitive.content
            dao.saveCharacter(CharacterRow(symbol, progress.toString()))
        }
    }

    data class DeleteCharacter(val symbol: String) : ProgressChange {
        override fun applyTo(dao: ProgressDao) = dao.deleteCharacter(symbol)
    }

    data class SaveWord(val progress: JsonObject) : ProgressChange {
        override fun applyTo(dao: ProgressDao) {
            val text = progress.getValue("text").jsonPrimitive.content
            dao.saveWord(WordRow(text, progress.toString()))
        }
    }

    data class DeleteWord(val text: String) : ProgressChange {
        override fun applyTo(dao: ProgressDao) = dao.deleteWord(text)
    }

    data class SaveGeneral(val general: JsonElement) : ProgressChange {
        override fun applyTo(dao: ProgressDao) = dao.saveGeneral(GeneralRow(data = general.toString()))
    }

    data class AddReviews(val reviews: JsonArray) : ProgressChange {
        override fun applyTo(dao: ProgressDao) = dao.addReviews(reviews.map(::readReview))
    }

    /** An import or an erase: everything is replaced by the file the engine made. */
    data class ReplaceEverything(val file: JsonObject) : ProgressChange {
        override fun applyTo(dao: ProgressDao) {
            dao.deleteAllCharacters()
            dao.deleteAllWords()
            dao.deleteAllReviews()
            dao.deleteGeneral()

            SaveGeneral(file.getValue("general")).applyTo(dao)
            AddReviews(file.getValue("reviews").jsonArray).applyTo(dao)

            for (progress in file.getValue("characters").jsonArray) {
                SaveCharacter(progress.jsonObject).applyTo(dao)
            }

            for (progress in file.getValue("words").jsonArray) {
                SaveWord(progress.jsonObject).applyTo(dao)
            }
        }
    }

    companion object {
        fun readAll(changes: JsonArray): List<ProgressChange> = changes.map { read(it.jsonObject) }

        private fun read(change: JsonObject): ProgressChange {
            return when (val kind = change.getValue("kind").jsonPrimitive.content) {
                "save-character" -> SaveCharacter(change.getValue("progress").jsonObject)
                "delete-character" -> DeleteCharacter(change.getValue("symbol").jsonPrimitive.content)
                "save-word" -> SaveWord(change.getValue("progress").jsonObject)
                "delete-word" -> DeleteWord(change.getValue("text").jsonPrimitive.content)
                "save-general" -> SaveGeneral(change.getValue("general"))
                "add-reviews" -> AddReviews(change.getValue("reviews").jsonArray)
                "replace-everything" -> ReplaceEverything(change.getValue("file").jsonObject)
                else -> error("The engine reported an unknown change \"$kind\".")
            }
        }

        private fun readReview(review: JsonElement): ReviewRow {
            val fields = review.jsonObject

            return ReviewRow(
                symbol = fields.getValue("symbol").jsonPrimitive.content,
                skill = fields.getValue("skill").jsonPrimitive.content,
                exerciseId = fields.getValue("exerciseId").jsonPrimitive.content,
                score = fields.getValue("score").jsonPrimitive.double,
                reviewedAt = fields.getValue("reviewedAt").jsonPrimitive.long,
            )
        }
    }
}
