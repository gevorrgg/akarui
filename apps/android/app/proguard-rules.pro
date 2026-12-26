# quickjs-kt brings its own keep rules for its JNI bridge.

# kotlinx.serialization keeps its generated serializers.
-keepattributes *Annotation*, InnerClasses
-keepclassmembers class app.akarui.android.protocol.** { *** Companion; *** serializer(...); }

# A voice keeps its recording's AssetFileDescriptor only so that it is not collected and closed while
# the voice reads through its file descriptor; nothing reads the field, so R8 would remove it.
-keepclassmembers class app.akarui.android.audio.RecordedSpeech { android.content.res.AssetFileDescriptor recordingFile; }
