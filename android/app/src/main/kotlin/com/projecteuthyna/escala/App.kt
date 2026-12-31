package com.projecteuthyna.escala

import android.app.Application
import androidx.lifecycle.DefaultLifecycleObserver
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.ProcessLifecycleOwner
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.phone.Phone

class App : Application() {
    override fun onCreate() {
        super.onCreate()
        Phone.prepare(this)
        Model.start(this)
        // The app is active while any of it is on the screen.
        ProcessLifecycleOwner.get().lifecycle.addObserver(object : DefaultLifecycleObserver {
            override fun onStart(owner: LifecycleOwner) { Model.active = true }
            override fun onStop(owner: LifecycleOwner) { Model.active = false }
        })
    }
}
