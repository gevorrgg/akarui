# quickjs-kt brings its own keep rules for its JNI bridge.

# kotlinx.serialization keeps its generated serializers.
-keepattributes *Annotation*, InnerClasses
-keepclassmembers class app.akarui.android.protocol.** { *** Companion; *** serializer(...); }
