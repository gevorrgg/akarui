plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.android)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
    alias(libs.plugins.ksp)
}

/** The repository root: the engine bundle, the content and the design tokens are shared with every app. */
val repositoryRoot: File = rootDir.resolve("../..").canonicalFile
val sharedAssets: Provider<Directory> = layout.buildDirectory.dir("generated/sharedAssets")

/** Copies what all apps share into the APK's assets, so there is one source of truth. */
val copySharedAssets by tasks.registering(Sync::class) {
    from(repositoryRoot.resolve("engine-dist/akarui-engine.js")) { into("engine") }
    from(repositoryRoot.resolve("public/content")) { into("content"); include("*.json") }
    from(repositoryRoot.resolve("spec/design-tokens.json")) { into("tokens") }
    from(repositoryRoot.resolve("apps/shared/fonts/klee-one.ttf")) { into("fonts") }
    into(sharedAssets)
}

android {
    namespace = "app.akarui.android"
    compileSdk = 35

    defaultConfig {
        applicationId = "app.akarui.android"
        minSdk = 26
        targetSdk = 35
        versionCode = 30000
        versionName = "3.0.0"
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    kotlinOptions {
        jvmTarget = "17"
    }

    buildFeatures {
        compose = true
    }

    sourceSets["main"].assets.srcDir(sharedAssets)

    // The content files are already compact JSON; compressing them again only slows reading.
    androidResources {
        noCompress += listOf("json")
    }
}

ksp {
    arg("room.schemaLocation", "$projectDir/schemas")
}

tasks.named("preBuild") { dependsOn(copySharedAssets) }

dependencies {
    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.lifecycle.viewmodel.compose)
    implementation(libs.androidx.lifecycle.runtime.compose)
    implementation(platform(libs.androidx.compose.bom))
    implementation(libs.androidx.compose.ui)
    implementation(libs.androidx.compose.foundation)
    implementation(libs.androidx.compose.material3)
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
}
