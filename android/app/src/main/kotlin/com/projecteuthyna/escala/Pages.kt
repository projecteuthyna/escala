package com.projecteuthyna.escala

import androidx.compose.runtime.Composable
import com.projecteuthyna.escala.account.AccountView
import com.projecteuthyna.escala.account.InviteView
import com.projecteuthyna.escala.account.ProfileView
import com.projecteuthyna.escala.governance.GovernanceTab
import com.projecteuthyna.escala.governance.OfficialView
import com.projecteuthyna.escala.governance.RoleView
import com.projecteuthyna.escala.governance.RulesView
import com.projecteuthyna.escala.home.HomeTab
import com.projecteuthyna.escala.home.LivingHereTab
import com.projecteuthyna.escala.messages.ConversationPage
import com.projecteuthyna.escala.messages.MessagesTab
import com.projecteuthyna.escala.messages.NeighborView
import com.projecteuthyna.escala.messages.RoomView
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Tab
import com.projecteuthyna.escala.news.NewsTab
import com.projecteuthyna.escala.news.StoryView

/** An app's first page. */
@Composable
fun Front(tab: Tab) = when (tab) {
    Tab.Home -> HomeTab()
    Tab.News -> NewsTab()
    Tab.Living -> LivingHereTab()
    Tab.Messages -> MessagesTab()
    Tab.Governance -> GovernanceTab()
}

/** A page opened from another. */
@Composable
fun Opened(route: Route) = when (route) {
    is Route.Conversation -> ConversationPage(route.id)
    is Route.Room -> RoomView(route.id)
    is Route.Neighbor -> NeighborView(route.id)
    is Route.Story -> StoryView(route.slug)
    is Route.Role -> RoleView(route.slug)
    is Route.Document -> OfficialView("/api/governance/documents/${route.slug}", "/governance/${route.slug}", if (route.slug == "bylaws") "The Bylaws" else "The Declaration", route.at)
    Route.Rules -> RulesView()
    is Route.Rule -> OfficialView("/api/governance/rules/${route.slug}", "/governance/rules/${route.slug}", "A rule", route.at)
    Route.Account -> AccountView()
    Route.Profile -> ProfileView()
    Route.Invite -> InviteView()
}
