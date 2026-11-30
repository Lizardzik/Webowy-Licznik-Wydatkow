document.addEventListener('DOMContentLoaded', function () {
    const navbarElement = document.getElementById('navbar');
    if (!navbarElement) {
        return;
    }

    const endpoints = {
        dropdownItems: navbarElement.getAttribute('data-dropdown-items-url') || '/Notification/GetDropdownItems',
        unreadCount: navbarElement.getAttribute('data-unread-count-url') || '',
        markRead: navbarElement.getAttribute('data-mark-read-url') || '',
        markReportRead: navbarElement.getAttribute('data-mark-report-read-url') || '/Notification/MarkReportRead',
        generateReport: navbarElement.getAttribute('data-generate-report-url') || '',
        reportsPage: navbarElement.getAttribute('data-reports-page-url') || '/Notification'
    };

    const darkModeToggle = document.getElementById('darkModeToggle');
    const darkModeIcon = document.getElementById('darkModeIcon');
    const syncfusionTheme = document.getElementById('syncfusion-theme');

    const profileImage = document.getElementById('profileImage');
    const profileTooltip = document.getElementById('profileTooltip');

    const notificationBell = document.getElementById('notificationBell');
    const bellTooltip = document.getElementById('bellTooltip');
    const transactionNotificationBadge = document.getElementById('transactionNotificationBadge');
    const notificationContent = document.getElementById('notificationContent');
    const markAllReadBtn = document.getElementById('markAllReadBtn');

    const weeklyReportIcon = document.getElementById('weeklyReportIcon');
    const reportTooltip = document.getElementById('reportTooltip');
    const weeklyReportBadge = document.getElementById('weeklyReportBadge');
    const reportContent = document.getElementById('reportContent');
    const generateReportBtn = document.getElementById('generateReportBtn');

    const tooltips = [bellTooltip, reportTooltip, profileTooltip].filter(Boolean);
    const POLL_INTERVAL_MS = 30000;
    let lastCheckedAt = 0;

    function updateDarkModeIcon(isDark) {
        if (!darkModeIcon) {
            return;
        }
        darkModeIcon.className = isDark ? 'fa-solid fa-sun' : 'fa-solid fa-moon';
    }

    function applyThemeMode(isDark) {
        document.documentElement.classList.toggle('dark-mode', isDark);
        document.body.classList.toggle('dark-mode', isDark);
        localStorage.setItem('expenseTracker_darkMode', isDark ? 'true' : 'false');

        if (syncfusionTheme) {
            syncfusionTheme.href = isDark
                ? 'https://cdn.syncfusion.com/ej2/25.2.3/fabric-dark.css'
                : 'https://cdn.syncfusion.com/ej2/25.2.3/fabric.css';
        }

        updateDarkModeIcon(isDark);
    }

    function closeAllTooltips(exceptTooltip) {
        tooltips.forEach(function (tooltip) {
            if (tooltip !== exceptTooltip) {
                tooltip.classList.remove('active');
            }
        });
    }

    function toggleTooltip(targetTooltip) {
        if (!targetTooltip) {
            return;
        }
        closeAllTooltips(targetTooltip);
        targetTooltip.classList.toggle('active');
    }

    function createDropdownItemElement(item, itemType) {
        const wrapper = document.createElement('div');
        wrapper.className = 'notification-item';

        const isReport = itemType === 2;
        const headerRow = document.createElement('div');
        headerRow.className = 'd-flex justify-content-between align-items-start gap-2';

        const leftGroup = document.createElement('div');
        leftGroup.className = 'd-flex align-items-start gap-2';

        const icon = document.createElement('i');
        icon.className = isReport
            ? 'fa-solid fa-chart-line text-success mt-1'
            : 'fa-solid fa-circle-plus text-primary mt-1';

        const titleSpan = document.createElement('span');
        titleSpan.className = isReport ? 'fw-bold' : 'fw-medium';
        titleSpan.textContent = item.title || '';

        leftGroup.appendChild(icon);
        leftGroup.appendChild(titleSpan);

        const dateSmall = document.createElement('small');
        dateSmall.className = 'text-muted text-nowrap';
        dateSmall.style.fontSize = '0.73rem';
        dateSmall.textContent = item.date || '';

        headerRow.appendChild(leftGroup);
        headerRow.appendChild(dateSmall);
        wrapper.appendChild(headerRow);

        if (item.subtitle) {
            const subtitleDiv = document.createElement('div');
            subtitleDiv.className = 'text-muted mt-1 ps-4';
            subtitleDiv.style.fontSize = '0.76rem';
            subtitleDiv.textContent = item.subtitle;
            wrapper.appendChild(subtitleDiv);
        }

        if (isReport) {
            const targetUrl = item.url || endpoints.reportsPage;
            wrapper.style.cursor = 'pointer';
            wrapper.setAttribute('role', 'button');
            wrapper.setAttribute('tabindex', '0');

            const openReport = function () {
                const separator = endpoints.markReportRead.includes('?') ? '&' : '?';
                fetch(endpoints.markReportRead + separator + 'id=' + encodeURIComponent(item.id), {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' }
                }).finally(function () {
                    window.location.href = targetUrl;
                });
            };

            wrapper.addEventListener('click', openReport);
            wrapper.addEventListener('keydown', function (event) {
                if (event.key === 'Enter' || event.key === ' ') {
                    event.preventDefault();
                    openReport();
                }
            });
        }

        return wrapper;
    }

    function loadDropdownItems(itemType, containerElement, emptyMessage) {
        if (!containerElement || !endpoints.dropdownItems) {
            return;
        }

        const separator = endpoints.dropdownItems.includes('?') ? '&' : '?';
        fetch(endpoints.dropdownItems + separator + 'type=' + itemType)
            .then(function (response) {
                if (!response.ok) {
                    throw new Error('Request failed');
                }
                return response.json();
            })
            .then(function (result) {
                containerElement.innerHTML = '';
                const items = result && result.success && Array.isArray(result.items) ? result.items : [];

                if (items.length === 0) {
                    containerElement.innerHTML = '<p class="text-muted small mb-0">' + emptyMessage + '</p>';
                    return;
                }

                items.forEach(function (item) {
                    containerElement.appendChild(createDropdownItemElement(item, itemType));
                });
            })
            .catch(function () {
            });
    }

    function postJsonAction(url, onSuccess) {
        if (!url) {
            return;
        }

        fetch(url, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' }
        })
            .then(function (response) {
                if (!response.ok) {
                    throw new Error('Request failed');
                }
                return response.json();
            })
            .then(function (result) {
                if (result && result.success && typeof onSuccess === 'function') {
                    onSuccess(result);
                }
            })
            .catch(function () {
            });
    }

    function checkNotifications(force) {
        if (!endpoints.unreadCount) {
            return;
        }
        if (document.hidden && !force) {
            return;
        }

        const now = Date.now();
        if (!force && now - lastCheckedAt < POLL_INTERVAL_MS) {
            return;
        }
        lastCheckedAt = now;

        fetch(endpoints.unreadCount)
            .then(function (response) {
                if (!response.ok) {
                    throw new Error('Request failed');
                }
                return response.json();
            })
            .then(function (result) {
                if (!result || !result.success) {
                    return;
                }

                if (transactionNotificationBadge) {
                    if (result.transactionCount > 0) {
                        transactionNotificationBadge.style.display = 'block';
                        transactionNotificationBadge.textContent = result.transactionCount > 9 ? '9+' : result.transactionCount;
                    } else {
                        transactionNotificationBadge.style.display = 'none';
                    }
                }

                if (weeklyReportBadge) {
                    if (result.hasWeeklyReport) {
                        weeklyReportBadge.classList.add('active');
                        weeklyReportBadge.textContent = '!';
                    } else {
                        weeklyReportBadge.classList.remove('active');
                    }
                }
            })
            .catch(function () {
            });
    }

    updateDarkModeIcon(document.documentElement.classList.contains('dark-mode') || document.body.classList.contains('dark-mode'));

    if (darkModeToggle) {
        darkModeToggle.addEventListener('click', function () {
            const isCurrentlyDark = document.body.classList.contains('dark-mode');
            applyThemeMode(!isCurrentlyDark);
        });
    }

    if (profileImage) {
        profileImage.addEventListener('error', function () {
            const fallbackSrc = profileImage.getAttribute('data-fallback-src');
            if (fallbackSrc && profileImage.src !== fallbackSrc) {
                profileImage.src = fallbackSrc;
            }
        });

        if (profileTooltip) {
            profileImage.addEventListener('click', function (event) {
                event.stopPropagation();
                toggleTooltip(profileTooltip);
            });
        }
    }

    if (notificationBell && bellTooltip) {
        notificationBell.addEventListener('click', function (event) {
            event.stopPropagation();
            toggleTooltip(bellTooltip);
            loadDropdownItems(1, notificationContent, 'Brak nowych powiadomień');
        });
    }

    if (weeklyReportIcon && reportTooltip) {
        weeklyReportIcon.addEventListener('click', function (event) {
            event.stopPropagation();
            toggleTooltip(reportTooltip);
            loadDropdownItems(2, reportContent, 'Brak dostępnych raportów');
        });
    }

    document.addEventListener('click', function (event) {
        const clickedInsideNavbarControl =
            (bellTooltip && bellTooltip.contains(event.target)) ||
            (notificationBell && notificationBell.contains(event.target)) ||
            (reportTooltip && reportTooltip.contains(event.target)) ||
            (weeklyReportIcon && weeklyReportIcon.contains(event.target)) ||
            (profileTooltip && profileTooltip.contains(event.target)) ||
            event.target === profileImage;

        if (!clickedInsideNavbarControl) {
            closeAllTooltips(null);
        }
    });

    if (markAllReadBtn) {
        markAllReadBtn.addEventListener('click', function (event) {
            event.preventDefault();
            const separator = endpoints.markRead.includes('?') ? '&' : '?';
            postJsonAction(endpoints.markRead + separator + 'type=1', function () {
                if (transactionNotificationBadge) {
                    transactionNotificationBadge.style.display = 'none';
                }
                if (notificationContent) {
                    notificationContent.innerHTML = '<p class="text-muted small mb-0">Brak nowych powiadomień</p>';
                }
            });
        });
    }

    if (generateReportBtn) {
        generateReportBtn.addEventListener('click', function (event) {
            event.preventDefault();
            postJsonAction(endpoints.generateReport, function () {
                if (weeklyReportBadge) {
                    weeklyReportBadge.classList.add('active');
                    weeklyReportBadge.textContent = '!';
                }
                loadDropdownItems(2, reportContent, 'Brak dostępnych raportów');
            });
        });
    }

    checkNotifications(true);
    setInterval(function () {
        checkNotifications(false);
    }, POLL_INTERVAL_MS);

    document.addEventListener('visibilitychange', function () {
        if (!document.hidden) {
            checkNotifications(false);
        }
    });
});