package com.projecteuthyna.escala.home

import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Service

/**
 * What a page last read, so it opens on that while it reads again. It is kept
 * only for whoever was signed in when it was read.
 */
class Seen<T> {
    private var by: Service? = null
    private var what: T? = null

    var last: T?
        get() = if (by === Model.service) what else null
        set(value) { by = Model.service; what = value }
}
