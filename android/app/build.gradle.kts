plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

// Номер сборки приходит из CI (номер запуска), локально — 1
val buildNumber = (System.getenv("BUILD_NUMBER") ?: "1").toInt()
val keystoreFile = System.getenv("ANDROID_KEYSTORE_FILE")

android {
    namespace = "uz.maktabtuch.app"
    compileSdk = 36

    defaultConfig {
        applicationId = "uz.maktabtuch.app"
        minSdk = 21
        targetSdk = 36
        versionCode = 100 + buildNumber
        versionName = "0.1.$buildNumber"
        // Панели — ARM; x86_64 только для проверки в эмуляторе (CI)
        ndk {
            abiFilters += listOf("arm64-v8a", "armeabi-v7a")
            if (System.getenv("INCLUDE_X86_64") == "1") abiFilters += "x86_64"
        }
    }

    signingConfigs {
        if (keystoreFile != null && file(keystoreFile).exists()) {
            create("release") {
                storeFile = file(keystoreFile)
                storePassword = System.getenv("ANDROID_KEYSTORE_PASSWORD")
                // Псевдоним и пароль ключа по умолчанию совпадают с хранилищем: достаточно двух секретов
                keyAlias = System.getenv("ANDROID_KEY_ALIAS")?.ifBlank { null } ?: "maktabtuch"
                keyPassword = System.getenv("ANDROID_KEY_PASSWORD")?.ifBlank { null } ?: System.getenv("ANDROID_KEYSTORE_PASSWORD")
            }
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
            signingConfig = signingConfigs.findByName("release") ?: signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    packaging {
        // cloudflared (доступ из дома) запускается как программа из папки нативных библиотек
        jniLibs.useLegacyPackaging = true
        resources.excludes += setOf("META-INF/*.kotlin_module", "kotlin/**", "DebugProbesKt.bin")
    }
}

kotlin {
    compilerOptions {
        jvmTarget.set(org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17)
    }
}

dependencies {
    // QR-коды для тестов и общей доски (чистая Java, без сервисов Google)
    implementation("com.google.zxing:core:3.5.3")
    // Распознавание рукописного текста (языковая модель скачивается при первом использовании)
    implementation("com.google.mlkit:digital-ink-recognition:18.1.0")
}

// Страницы для телефонов учеников и открытый ключ лицензии — общие с Windows-версией
val sharedAssets = layout.buildDirectory.dir("generated/sharedAssets")
val copySharedAssets by tasks.registering(Copy::class) {
    from("../../src/Maktabtuch/Quiz") { include("*.html") }
    from("../../src/Maktabtuch/Assets") { include("license-public.txt") }
    into(sharedAssets)
}
android.sourceSets.getByName("main").assets.srcDir(sharedAssets)
tasks.named("preBuild") { dependsOn(copySharedAssets) }
