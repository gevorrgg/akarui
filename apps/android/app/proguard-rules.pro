# quickjs-kt brings its own keep rules for its JNI bridge.

# kotlinx.serialization keeps its generated serializers.
-keepattributes *Annotation*, InnerClasses
-keepclassmembers class app.akarui.android.protocol.** { *** Companion; *** serializer(...); }

# The recording must outlive every read through the borrowed file descriptor, even in minified builds.
-keepclassmembers class app.akarui.android.audio.RecordedSpeech { android.content.res.AssetFileDescriptor recordingFile; }
