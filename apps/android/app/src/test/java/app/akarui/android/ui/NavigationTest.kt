package app.akarui.android.ui

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

/** Android Back follows visited destinations, not the index of a tab in a particular window size. */
class NavigationTest {
    private val home = Screen.OnPage(Page.Learn)

    @Test
    fun lessonsFollowLearnOnEveryWindowSize() {
        assertEquals(listOf("Learn", "Lessons", "Cards", "Progress", "Settings"), Page.compactPages.map { it.title })
        val wide = listOf("Learn", "Lessons", "Cards", "Exercises", "Reading", "Progress", "Settings")
        assertEquals(wide, Page.sidebarPages.map { it.title })
        assertEquals(wide, Page.entries.map { it.title })
    }

    @Test
    fun backRetracesTabsBeforeTheSystemCanLeaveTheApp() {
        val cards = home.visit(Page.Cards)
        val lessons = cards.visit(Page.Decks)
        val settings = lessons.visit(Page.Settings)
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
    fun jumpingToStudyDaysDoesNotChangeTheNextOrdinaryProgressVisit() {
        val calendar = home.visit(Page.Progress, opensStudyDays = true)
        assertEquals(home, calendar.back())
        assertEquals(false, calendar.back()?.visit(Page.Progress)?.opensStudyDays)
    }
}
