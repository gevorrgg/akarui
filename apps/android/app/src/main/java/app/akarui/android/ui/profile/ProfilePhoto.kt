package app.akarui.android.ui.profile

import android.content.ContentResolver
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Matrix
import android.graphics.Paint
import android.media.ExifInterface
import android.net.Uri
import android.util.Base64
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.ByteArrayOutputStream
import java.io.IOException

private const val PHOTO_SIDE = 256

/**
 * Read only the chosen document. Bound the decode before allocating pixels, apply its orientation,
 * then re-encode a square crop without location or other metadata. The UI masks it to a circle.
 */
internal suspend fun profilePhoto(resolver: ContentResolver, address: Uri): String = withContext(Dispatchers.IO) {
    fun input() = resolver.openInputStream(address) ?: throw IOException("Could not open the selected image.")
    val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
    input().use { BitmapFactory.decodeStream(it, null, bounds) }
    require(bounds.outWidth > 0 && bounds.outHeight > 0) { "Choose a readable image." }
    val orientation = try {
        input().use { ExifInterface(it).getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL) }
    } catch (_: IOException) {
        ExifInterface.ORIENTATION_NORMAL
    }
    val options = BitmapFactory.Options().apply {
        inSampleSize = 1
        while (maxOf(bounds.outWidth, bounds.outHeight) / inSampleSize > PHOTO_SIDE * 4) inSampleSize *= 2
    }
    val bitmap = input().use { BitmapFactory.decodeStream(it, null, options) }
        ?: throw IOException("The selected image could not be decoded.")
    try {
        encodeProfilePhoto(bitmap, orientation)
    } finally {
        bitmap.recycle()
    }
}

/** Paint around the source centre so mirrored and rotated camera frames crop the same way. */
internal fun encodeProfilePhoto(source: Bitmap, orientation: Int): String {
    val image = Bitmap.createBitmap(PHOTO_SIDE, PHOTO_SIDE, Bitmap.Config.ARGB_8888)
    val scale = PHOTO_SIDE.toFloat() / minOf(source.width, source.height)
    val transform = Matrix().apply {
        setTranslate(-source.width / 2f, -source.height / 2f)
        when (orientation) {
            ExifInterface.ORIENTATION_FLIP_HORIZONTAL -> postScale(-1f, 1f)
            ExifInterface.ORIENTATION_FLIP_VERTICAL -> postScale(1f, -1f)
            ExifInterface.ORIENTATION_ROTATE_90 -> postRotate(90f)
            ExifInterface.ORIENTATION_ROTATE_180 -> postRotate(180f)
            ExifInterface.ORIENTATION_ROTATE_270 -> postRotate(270f)
            ExifInterface.ORIENTATION_TRANSPOSE -> { postRotate(90f); postScale(-1f, 1f) }
            ExifInterface.ORIENTATION_TRANSVERSE -> { postRotate(90f); postScale(1f, -1f) }
        }
        postScale(scale, scale)
        postTranslate(PHOTO_SIDE / 2f, PHOTO_SIDE / 2f)
    }
    try {
        Canvas(image).apply {
            drawColor(Color.WHITE)
            drawBitmap(source, transform, Paint(Paint.FILTER_BITMAP_FLAG))
        }
        val output = ByteArrayOutputStream()
        check(image.compress(Bitmap.CompressFormat.JPEG, 85, output)) { "Could not save this image." }
        return Base64.encodeToString(output.toByteArray(), Base64.NO_WRAP)
    } finally {
        image.recycle()
    }
}
