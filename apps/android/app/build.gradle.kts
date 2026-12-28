import java.util.Properties

plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
    alias(libs.plugins.ksp)
}

/** The repository root: the engine bundle, the content and the design tokens are shared with every app. */
val repositoryRoot: File = rootDir.resolve("../..").canonicalFile

/** Copies what all apps share into the APK's assets, so there is one source of truth. */
abstract class CopySharedAssets : DefaultTask() {
    @get:InputFiles
    @get:PathSensitive(PathSensitivity.RELATIVE)
    abstract val engine: ConfigurableFileCollection

    @get:InputFiles
    @get:PathSensitive(PathSensitivity.RELATIVE)
    abstract val content: ConfigurableFileCollection

    @get:InputFiles
    @get:PathSensitive(PathSensitivity.RELATIVE)
    abstract val tokens: ConfigurableFileCollection

    @get:InputFiles
    @get:PathSensitive(PathSensitivity.RELATIVE)
    abstract val font: ConfigurableFileCollection

    /** The reading library (npm run reading), opened from a copy in the app's files. */
    @get:InputFiles
    @get:PathSensitive(PathSensitivity.RELATIVE)
    abstract val reading: ConfigurableFileCollection

    /** Only the two published recordings and their matching indexes, never local voice experiments. */
    @get:InputFiles
    @get:PathSensitive(PathSensitivity.RELATIVE)
    abstract val speech: ConfigurableFileCollection

    @get:OutputDirectory
    abstract val outputDirectory: DirectoryProperty

    @get:Inject
    abstract val files: FileSystemOperations

    @TaskAction
    fun copy() {
        val engineFile = engine.singleFile
        check(engineFile.exists()) { "The engine bundle is missing: run `npm run engine` in the repository first." }

        files.sync {
            from(engine) { into("engine") }
            from(content) { into("content") }
            from(tokens) { into("tokens") }
            from(font) { into("fonts") }
            from(reading) { into("reading") }
            from(speech) { into("speech") }
            into(outputDirectory)
        }
    }
}

val copySharedAssets = tasks.register<CopySharedAssets>("copySharedAssets") {
    engine.from(repositoryRoot.resolve("engine-dist/akarui-engine.js"))
    content.from(fileTree(repositoryRoot.resolve("public/content")) { include("*.json") })
    tokens.from(repositoryRoot.resolve("spec/design-tokens.json"))
    font.from(repositoryRoot.resolve("apps/shared/fonts/klee-one.ttf"))
    reading.from(repositoryRoot.resolve("content-packs/reading/akarui-reading.sqlite"))
    speech.from(fileTree(repositoryRoot.resolve("content-packs/speech")) {
        for (voice in listOf("female", "male")) {
            include("akarui-speech-$voice.caf", "akarui-speech-$voice-index.json")
        }
    })
}

androidComponents {
    onVariants { variant ->
        variant.sources.assets?.addGeneratedSourceDirectory(copySharedAssets, CopySharedAssets::outputDirectory)

        // The device tests replay the recorded engine exchanges that every platform is checked against.
        variant.deviceTests.values.forEach { deviceTest ->
            deviceTest.sources.assets?.addStaticSourceDirectory(repositoryRoot.resolve("spec/vectors").path)
        }
    }
}

/**
 * The release signing key, kept outside the repository: a properties file named by the Gradle property
 * or environment variable AKARUI_SIGNING (storeFile, storePassword, keyAlias, keyPassword). Without it
 * release builds are unsigned. See docs/RELEASING.md.
 */
val releaseSigning: Properties? = run {
    val signingFile = (findProperty("AKARUI_SIGNING") as String?) ?: System.getenv("AKARUI_SIGNING")
    signingFile?.let { path -> Properties().apply { file(path).inputStream().use { input -> load(input) } } }
}

android {
    namespace = "app.akarui.android"
    compileSdk {
        version = release(37) {
            minorApiLevel = 1
        }
    }

    defaultConfig {
        applicationId = "app.akarui.android"
        minSdk = 26
        targetSdk = 37
        versionCode = 30501
        versionName = "3.5.1"
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    signingConfigs {
        if (releaseSigning != null) {
            create("release") {
                storeFile = file(releaseSigning.getProperty("storeFile"))
                storePassword = releaseSigning.getProperty("storePassword")
                keyAlias = releaseSigning.getProperty("keyAlias")
                keyPassword = releaseSigning.getProperty("keyPassword")
            }
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.findByName("release")
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    buildFeatures {
        compose = true
        // For the version shown in Settings.
        buildConfig = true
    }

    // The speech decoder seeks into the APK with AssetManager.openFd, which requires uncompressed CAF.
    androidResources {
        noCompress += listOf("json", "sqlite", "caf")
    }
}

kotlin {
    jvmToolchain(17)
}

ksp {
    arg("room.schemaLocation", "$projectDir/schemas")
}

dependencies {
    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.lifecycle.viewmodel.compose)
    implementation(libs.androidx.lifecycle.runtime.compose)
    implementation(platform(libs.androidx.compose.bom))
    implementation(libs.androidx.compose.ui)
    implementation(libs.androidx.compose.foundation)
    implementation(libs.androidx.compose.material3)
    implementation(libs.androidx.compose.material3.navigation.suite)
    implementation(libs.androidx.compose.material3.adaptive)
    implementation(libs.androidx.compose.material.icons)
    implementation(libs.androidx.compose.ui.tooling.preview)
    debugImplementation(libs.androidx.compose.ui.tooling)
    implementation(libs.androidx.room.runtime)
    implementation(libs.androidx.room.ktx)
    ksp(libs.androidx.room.compiler)
    implementation(libs.androidx.documentfile)
    implementation(libs.kotlinx.serialization.json)
    implementation(libs.kotlinx.coroutines.android)
    implementation(libs.quickjs.android)

    testImplementation(libs.junit)
    androidTestImplementation(libs.androidx.test.runner)
    androidTestImplementation(libs.androidx.test.junit)
    androidTestImplementation(libs.androidx.window.testing)
    androidTestImplementation(platform(libs.androidx.compose.bom))
    androidTestImplementation(libs.androidx.compose.ui.test.junit4)
    debugImplementation(libs.androidx.compose.ui.test.manifest)
}
