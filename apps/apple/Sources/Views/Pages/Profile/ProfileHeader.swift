import SwiftUI

/// Appears only in the native sidebar; the adaptive tab bar uses its ordinary Profile tab.
struct ProfileSidebarButton: View {
    // UIKit can measure a sidebar header before installing the host's environment
    // during rotation. Supply the actual observable models instead of looking them up.
    let state: AppState
    let navigator: Navigator
    let appearance: AkaruiAppearance
    var onSelection: () -> Void = {}
    #if os(macOS)
    private let avatarSize: CGFloat = 34
    #else
    private let avatarSize: CGFloat = 40
    @State private var hovered = false
    #endif

    private var selected: Bool { navigator.page == .profile }

    var body: some View {
        if let identity = state.identity {
            Button {
                navigator.page = .profile
                onSelection()
            } label: {
                HStack(spacing: 10) {
                    ProfileAvatar(identity: identity, size: avatarSize)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(identity.name)
                            .font(.body.weight(.semibold))
                            .lineLimit(2)
                            .fixedSize(horizontal: false, vertical: true)
                        Text("Profile").font(.subheadline).foregroundStyle(.secondary)
                    }
                    Spacer(minLength: 0)
                }
                #if os(macOS)
                // The sidebar List supplies the row background, hover and insets.
                .padding(.vertical, 2)
                #else
                .padding(8)
                .background {
                    RoundedRectangle(cornerRadius: 14, style: .continuous)
                        .fill(selected ? appearance.colors.controlTint.opacity(0.16) : Color.primary.opacity(hovered ? 0.06 : 0))
                }
                #endif
                .contentShape(Rectangle())
            }
            #if os(iOS)
            .onHover { hovered = $0 }
            #endif
            .buttonStyle(.plain)
            .accessibilityIdentifier("sidebar.profile")
            .accessibilityLabel("Profile")
            .accessibilityValue(identity.name)
            .accessibilityAddTraits(selected ? .isSelected : [])
            #if os(iOS)
            .padding(.vertical, 6)
            #endif
        }
    }
}

/// Editing targets only the identity. The adjacent gear goes to app settings, never
/// exercise settings. On Mac that command belongs to the application menu.
struct ProfileHeader: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @State private var editing = false

    var body: some View {
        if let identity = state.identity {
            HStack(spacing: 16) {
                Button { editing = true } label: {
                    HStack(spacing: 16) {
                        ProfileAvatar(identity: identity, size: 72)
                        Text(identity.name)
                            .font(.title2.weight(.semibold))
                            .multilineTextAlignment(.leading)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                    .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .help("Edit Profile")
                .accessibilityLabel("Edit Profile")
                .accessibilityValue(identity.name)
                .accessibilityIdentifier("profile.edit")
                .sheet(isPresented: $editing) {
                    ProfileEditor(identity: identity)
                }
                Spacer(minLength: 0)
                #if os(iOS)
                Button {
                    navigator.profilePath.append(.generalSettings)
                } label: {
                    Image(systemName: "gearshape")
                        .font(.title3)
                        .frame(width: 44, height: 44)
                        .contentShape(Rectangle())
                }
                .accessibilityLabel("Settings")
                .accessibilityIdentifier("profile.settings")
                #endif
            }
            .padding(.bottom, 6)
        }
    }
}

/// A prepared image is shared by both headers and the editor. No image work during layout.
struct ProfileAvatar: View {
    @Environment(\.akarui) private var appearance
    let identity: LearnerIdentity
    let size: CGFloat

    var body: some View {
        Group {
            if let image = identity.photo?.image ?? identity.illustration {
                Image(decorative: image, scale: 1)
                    .resizable()
                    .scaledToFill()
            } else {
                Text(identity.name.prefix(1).uppercased())
                    .font(.system(size: size * 0.44, weight: .semibold))
                    .foregroundStyle(appearance.colors.controlTint)
            }
        }
        .frame(width: size, height: size)
        .background(appearance.colors.controlTint.opacity(0.1))
        .clipShape(Circle())
        .accessibilityHidden(true)
    }
}
