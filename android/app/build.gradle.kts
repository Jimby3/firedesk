plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

android {
    namespace = "com.jimby.firedesk"
    compileSdk = 34
    defaultConfig {
        applicationId = "com.jimby.firedesk"
        minSdk = 28
        // Sideloaded only. 28 matches Fire OS 7 and avoids newer background limits.
        targetSdk = 28
        versionCode = 1
        versionName = "0.2"
        buildConfigField("String", "PC_URL", "\"http://10.0.0.221:47800/\"")
    }
    buildFeatures { buildConfig = true }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
}
