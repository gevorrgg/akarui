package app.akarui.android.ui

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

/** Android Back follows visited destinations, not the index of a tab in a particular window size. */
class NavigationTest {
    private val home = Screen.OnPage(Page.Learn)

    @Test
    fun lessonsFollowLearnOnEveryWindowSize() {
        val titles = listOf("Learn", "Lessons", "Reading", "Cards", "Profile")
        assertEquals(titles, Page.compactPages.map { it.title })
        assertEquals(titles, Page.sidebarPages.map { it.title })
        assertEquals(titles, Page.entries.map { it.title })
    }

    @Test
    fun profileOwnsNestedPagesEvenAfterRecreationOrAnUpgrade() {
        val profile = home.visit(Page.Profile)
        for (child in ProfileDetail.entries) {
            val detail = profile.openDetail(child)
            assertEquals(Page.Profile, detail.page)
            assertEquals(profile, detail.back())
            assertEquals(detail, restoredDestination(listOf("Learn", "Profile", child.name)))
            assertEquals(detail, restoredDestination(listOf("Learn", child.name)))
        }
        assertEquals(profile, restoredDestination(listOf("Learn", "Progress")))
        assertEquals(profile, home.openDetail(ProfileDetail.Exercises, exerciseSettings = true).back())
    }

    @Test
    fun backRetracesTabsBeforeTheSystemCanLeaveTheApp() {
        val cards = home.visit(Page.Cards)
        val lessons = cards.visit(Page.Decks)
        val settings = lessons.visit(Page.Profile)
        assertEquals(lessons, settings.back())
        assertEquals(cards, lessons.back())
        assertEquals(home, cards.back())
        assertNull(home.back())
    }

    @Test
    fun repeatedVisitsCannotCreateLoopsAndSelectingLearnResetsHistory() {
        val revisited = home.visit(Page.Cards).visit(Page.Decks).visit(Page.Cards).visit(Page.Cards)
        assertEquals(listOf(Page.Learn, Page.Decks), revisited.previousPages)
        assertEquals(home, revisited.back()?.back())
        assertEquals(home, revisited.visit(Page.Learn))
    }

    @Test
    fun jumpingToStudyDaysDoesNotChangeTheNextOrdinaryProfileVisit() {
        val calendar = home.visit(Page.Profile, opensStudyDays = true)
        assertEquals(home, calendar.back())
        assertEquals(false, calendar.back()?.visit(Page.Profile)?.opensStudyDays)
    }
}
