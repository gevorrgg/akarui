# The engine calls the host through QuickJS's Java bridge, which finds methods by reflection.
-keep interface app.akarui.android.engine.EngineHostFunctions { *; }
-keep class * implements app.akarui.android.engine.EngineHostFunctions { *; }
-keep class app.cash.quickjs.** { *; }

# kotlinx.serialization keeps its generated serializers.
-keepattributes *Annotation*, InnerClasses
-keepclassmembers class app.akarui.android.protocol.** { *** Companion; *** serializer(...); }
