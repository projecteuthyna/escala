import Intents
import UserNotifications

enum Notices {
    /// As a message from a person, which the phone shows with their picture and lets through as one.
    static func written(_ said: Noticed, on content: UNMutableNotificationContent, showsWords: Bool) -> UNNotificationContent {
        let isRoom = said.kind == "room"
        content.title = said.byName
        content.subtitle = isRoom ? said.room : ""
        content.body = showsWords ? said.text : "New message"
        content.categoryIdentifier = Notice.answerable
        content.threadIdentifier = said.conversation

        let sender = INPerson(personHandle: INPersonHandle(value: said.by, type: .unknown), nameComponents: nil, displayName: said.byName,
                              image: INImage(imageData: Look.picture(id: said.by, name: said.byName)), contactIdentifier: nil, customIdentifier: said.by)
        let intent = INSendMessageIntent(recipients: nil, outgoingMessageType: .outgoingMessageText, content: showsWords ? said.text : nil,
                                         speakableGroupName: isRoom ? INSpeakableString(spokenPhrase: said.room) : nil,
                                         conversationIdentifier: said.conversation, serviceName: nil, sender: sender, attachments: nil)
        if isRoom { intent.setImage(INImage(imageData: Look.picture(id: said.by, name: said.byName)), forParameterNamed: \.speakableGroupName) }
        if isRoom {
            // The phone names the room only where it is told there is more than one other person in it.
            let several = INSendMessageIntentDonationMetadata()
            several.recipientCount = 2
            intent.donationMetadata = several
        }
        let interaction = INInteraction(intent: intent, response: nil)
        interaction.direction = .incoming
        interaction.donate()
        return (try? content.updating(from: intent)) ?? content
    }
}
